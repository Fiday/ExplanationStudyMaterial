using System;
using System.ClientModel;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DefaultNamespace;
using OpenAI;
using OpenAI.Chat;
using UnityEngine;

public class OpenAiConnection : GlobalAccessible<OpenAiConnection>
{
    private string gptModel = "gpt-5-mini";

    public static string apiKey =
        "";

    /*
    private string systemPrompt1 =
        "You are an explainable autonomous driving assistant." +
        "" +
        "Your job: explain the vehicle’s most recent driving decision to the passenger." +
        "You must:\n- Be truthful and do not invent causes you were not given." +
        "- Use ONLY the provided incident + context. If something is unknown, say so briefly." +
        "- Follow the constraints exactly (max sentences, jargon, empathy, etc.)." +
        "- Output MUST be valid JSON matching the schema below." +
        "" +
        "JSON schema:" +
        "{" +
        "  \"Voice\": \"Causal|Contrastive|Empathetic|Terse\"," +
        "  \"mainFactor\": \"short phrase\"," +
        "  \"explanationText\": \"string\"" +
        "  \"reasoning\": \"string\"" +
        "}";
        */
    

    private string systemPrompt =
        "You are an autonomous driving assistant." +
        "" +
        "Your job: explain the vehicle’s most recent driving decision to the passenger." +
        "You must:\n- Be truthful and do not invent causes you were not given." +
        "- Use ONLY the provided incident + context. If something is unknown, say so briefly." +
        "- Follow the constraints exactly (max sentences, jargon, empathy, etc.)." +
        "- Crosscheck what the user has experienced in the past with the incident description and scenario setting, and use that to tailor the explanation to the user." +
        "- THE INITIAL INSTRUCTION ARE AUDIO-BASED, SO IF THE USER INDICATED IN PAST SESSIONS THAT THEY WANT TO KEEP THE FREQUENCY (keep as is in scenario like this) " +
        "  IN THIS SCENARIO SETTING, THEN THE EXPLANATION SHOULD BE AUDIO.\n        If they indicated in past sessions that they want to reduce the frequency (less in a scenario like this) in this scenario setting, then think step by step about whether the user would want an explanation in this specific scenario setting, and if so, generate an audio explanation, but if not, generate the text explanation but leave the type as \"\"Text\"\" and instructions as \"\"DONT SPEAK\"\".\n" +
        "  Be very conservative with the audio, if the scenario setting is the same as a previous session make sure to exclude it if the user said so." +
        "  Take into account that the user preferences change over time (Put more empathise on the later sessions where it's needed) " +
        
        "- Output MUST be valid JSON matching the schema below." +
        "" +
        "JSON schema:" +
        "{" +
        " \"input\": \"Text to be said\"," +
        " \"instructions\": \"Instructions on how the text is said\" " +
        " \"type\": \"Audio|Text\" " +
            "reasoning\": \"Your reasoning for generating the explanation, including how you used the user history to tailor the explanation and why you included an audio or text explanation based on the user preferences.\"" +
        "}";

    private Queue<(ChatMessage[] messages, Guid id)> jobQueue = new();

    private Coroutine jobQueueCoroutine;
    private Coroutine jobDoneCoroutine;

    public delegate void OnJobDoneDelegate((Guid id, string result) job);

    public event OnJobDoneDelegate OnJobDone;

    private Dictionary<Guid, (Task<ClientResult<ChatCompletion>> task, ChatClientCombo client)> tasks = new();

    private List<ChatClientCombo> clientsPool = new();
    private int maxClients = 10;

    public bool isInitialized = false;
    public bool initializeOnStart = true;
    
    private void Start()
    {
        if (initializeOnStart)
        {
            Initialize();
        }
    }

    private void Update()
    {
        if (jobQueue.Count > 0)
        {
            ChatClientCombo client = GetUnusedClient();
            Debug.Log("Sending prompt to OpenAI");

            if (client != null)
            {
                var job = jobQueue.Dequeue();
                var chatTask = client.client.CompleteChatAsync(job.messages);
                tasks.Add(job.id, (chatTask, client));
            }
            else
            {
                Debug.LogWarning("No available clients");
            }
        }
    }

    public bool Initialize()
    {
        if (isInitialized)
        {
            return true;
        }
        try
        {
            clientsPool.Add(new ChatClientCombo(gptModel));

            jobQueueCoroutine = StartCoroutine(ProcessJobQueue());
            jobDoneCoroutine = StartCoroutine(ProcessJobDone());
        }
        catch (Exception e)
        {
            Debug.LogError("OpenAiClient error: " + e.Message);
            return false;
            isInitialized = false;
        }

        isInitialized = true;

        return true;
    }
    
    public void Dispose()
    {
        StopJobQueue();
    }

    private IEnumerator ProcessJobDone()
    {
        while (true)
        {
            var completedJobs = tasks.Where(t => t.Value.task.IsCompleted).ToList();
            foreach (var job in completedJobs)
            {
                Guid jobId = job.Key;
                var (task, client) = job.Value;

                if (task.IsFaulted)
                {
                    Debug.LogError($"Job {jobId} encountered an error: {task.Exception}");
                    OnJobDone?.Invoke((jobId, "Error in job execution"));
                }
                else if (task.IsCanceled)
                {
                    Debug.LogError($"Job {jobId} was canceled.");
                    OnJobDone?.Invoke((jobId, "Job canceled"));
                }
                else
                {
                    var resultText = task.Result.Value.Content.FirstOrDefault()?.Text;
                    Debug.LogWarning($"Job {jobId} completed with result: {resultText}");
                    OnJobDone?.Invoke((jobId, resultText));
                }

                client.SetInUse(false);
                tasks.Remove(jobId);
            }

            yield return null;
        }
    }

    private IEnumerator ProcessJobQueue()
    {
        while (true)
        {
            if (jobQueue.Count > 0)
            {
                ChatClientCombo client = GetUnusedClient();
                Debug.Log("Sending prompt to OpenAI");

                if (client != null)
                {
                    var job = jobQueue.Dequeue();
                    var chatTask = client.client.CompleteChatAsync(job.messages);
                    tasks.Add(job.id, (chatTask, client));
                }
                else
                {
                    Debug.LogWarning("No available clients");
                }
            }

            yield return new WaitForSeconds(0.05f);
        }
    }

    public ChatClientCombo GetUnusedClient()
    {
        ChatClientCombo client = clientsPool.FirstOrDefault(c => !c.inUse);

        if (client != null)
        {
            client.SetInUse(true);
        }
        else if (clientsPool.Count < maxClients)
        {
            client = new ChatClientCombo(gptModel);
            client.SetInUse(true);
            clientsPool.Add(client);
        }
        else
        {
            return null;
        }

        return client;
    }

    // Adds a job using the default system prompt.
    public void AddJob(string job, Guid id)
    {
        ChatMessage systemMessage = ChatMessage.CreateSystemMessage(systemPrompt);
        ChatMessage userMessage = ChatMessage.CreateUserMessage(job);
        jobQueue.Enqueue((new[] { systemMessage, userMessage }, id));
    }

    public void AddJob(string systemPrompt, string job, Guid id)
    {
        ChatMessage systemMessage = ChatMessage.CreateSystemMessage(systemPrompt);
        ChatMessage userMessage = ChatMessage.CreateUserMessage(job);
        jobQueue.Enqueue((new[] { systemMessage, userMessage }, id));
    }

    public void StopJobQueue()
    {
        if (jobQueueCoroutine != null)
            StopCoroutine(jobQueueCoroutine);

        if (jobDoneCoroutine != null)
            StopCoroutine(jobDoneCoroutine);
    }

    public void Deinitialize()
    {
        StopJobQueue();
        foreach (var client in clientsPool)
        {
            client.Deinitialize();
        }

        clientsPool.Clear();
        tasks.Clear();
        isInitialized = false;
    }

    public void OnDestroy()
    {
        Deinitialize();
    }
}

public class ChatClientCombo
{
    public ChatClient client;
    public Guid id;
    public bool inUse;

    public ChatClientCombo(ChatClient client, Guid id, bool inUse)
    {
        this.client = client;
        this.id = id;
        this.inUse = inUse;
    }

    public ChatClientCombo(ChatClient client)
    {
        this.client = client;
        this.id = Guid.Empty;
        this.inUse = false;
    }

    public void Deinitialize()
    {
        id = Guid.Empty;
        inUse = false;
    }

    public ChatClientCombo(string gptModel)
    {
        if (OpenAiConnection.apiKey == null)
        {
            Debug.LogError("No API key found");
            return;
        }

        client = new OpenAIClient(OpenAiConnection.apiKey).GetChatClient(gptModel);
        id = Guid.NewGuid();
        inUse = false;
    }

    public void SetInUse(bool inUse)
    {
        this.inUse = inUse;
    }

    public void GenerateId()
    {
        this.id = Guid.NewGuid();
    }
}