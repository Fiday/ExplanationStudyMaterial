using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DefaultNamespace;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class SocketClient : GlobalAccessible<SocketClient>
{
    [TextArea(3, 15)] [SerializeField] private string instructions =
        "I send you a Message and some parameters of how I would like them to be read." +
        "You dont say anything else, just the message.";

    [SerializeField] private string SpecialInstruction = "";

    [Header("Print messages")] [SerializeField]
    private bool printMessages = false;

    [Header("Model settings")] private string toolChoice = "auto";

    [Range(0.6f, 1.2f)] [SerializeField] private float temperature = 0.8f;

    private ClientWebSocket ws;

    private Uri uri = new("wss://api.openai.com/v1/realtime?model=gpt-realtime");


    [SerializeField] private bool useTTS = false;

    public delegate void OnMessageDelegate(string result);

    public event OnMessageDelegate OnResponseMessage;
    public event OnMessageDelegate OnAudioDeltaMessage;
    public event OnMessageDelegate OnTextDeltaMessage;
    public event OnMessageDelegate OnAudioDoneMessage;
    public event OnMessageDelegate OnTextDoneMessage;

    public event OnMessageDelegate OnVoiceTranscriptDoneMessage;
    public event OnMessageDelegate OnResponseDoneMessage;

    private Coroutine sendCoroutine;
    private Coroutine receiveCoroutine;
    private Coroutine audioCoroutine;

    private Queue<string> audioQueue = new();
    private Queue<string> messageQueue = new();


    public async Task ConnectAsync()
    {
        ws = new ClientWebSocket();

        string secret = OpenAiConnection.apiKey;

        if (secret == null)
        {
            Debug.LogError("Failed to get secret");
            return;
        }

        ws.Options.SetRequestHeader("Authorization", "Bearer " + secret);

        
            ws.Options.SetRequestHeader("OpenAI-Beta", "realtime=v1");
            await ws.ConnectAsync(uri, CancellationToken.None);
        
    }

    public void AddSpecialInstruction(string instruction)
    {
        SpecialInstruction = instruction;
    }

    public bool Initialize()
    {
        try
        {
            if (ws.State != WebSocketState.Open)
            {
                Debug.LogError("Failed to connect");
                return false;
            }

            UpdateSession();
            sendCoroutine = StartCoroutine(WorkOnMessageQueue());
            receiveCoroutine = StartCoroutine(ReceiveMessage());
            audioCoroutine = StartCoroutine(WorkOnAudioQueue());
        }
        catch (Exception e)
        {
            Debug.LogError("SocketClient error: " + e.Message);
            return false;
        }

        return true;
    }

    public void Disconnect()
    {
        //ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);

        ws?.Dispose();

        if (receiveCoroutine != null)
        {
            StopCoroutine(receiveCoroutine);
        }

        if (sendCoroutine != null)
        {
            StopCoroutine(sendCoroutine);
        }

        if (audioCoroutine != null)
        {
            StopCoroutine(audioCoroutine);
        }

        receiveCoroutine = null;
        sendCoroutine = null;
        audioCoroutine = null;
    }

    private IEnumerator WorkOnAudioQueue()
    {
        while (true)
        {
            if (audioQueue.Count > 0)
            {
                string audioData = audioQueue.Dequeue();
                AppendAudioData(audioData);
            }

            yield return null;
        }
    }

    public void UpdateSession()
    {
        string json = JsonConvert.SerializeObject(new
        {
            type = "session.update",
            session = new
            {
                modalities = new[] { "text", "audio" },
                instructions = instructions + (SpecialInstruction.Length > 0
                    ? "\nSpecial Instructions:\n" + SpecialInstruction
                    : ""),
                voice = "marin",
                model = "gpt-realtime-1.5",
                input_audio_transcription = new
                {
                    model = "gpt-4o-mini-transcribe"
                },
                tool_choice = toolChoice,
                temperature = temperature /*,
                turn_detection = new
                {
                    type = "server_vad",
                    threshold = silenceThreshold,
                    prefix_padding_ms = prefixPaddingMs,
                    silence_duration_ms = silenceDurationMs
                }*/
            }
        });

        json = json[..^2] + ",\"turn_detection\": null}}";

        messageQueue.Enqueue(json);
    }

    private void OnMessage(string message)
    {
        OnResponseMessage?.Invoke(message);

        JObject response = JsonConvert.DeserializeObject<JObject>(message);

        response.TryGetValue("type", out var type);

        if (type == null)
        {
            if (printMessages)
                Debug.Log("No Type: " + message);
            return;
        }

        string value = type.Value<string>();

        switch (value)
        {
            case "response.audio.delta":
                OnAudioDeltaMessage?.Invoke(response["delta"].Value<string>());
                break;
            case "response.audio.done":
                Debug.Log("Audio done message received");
                OnAudioDoneMessage?.Invoke("");
                break;
            case "response.audio_transcript.delta":
                OnTextDeltaMessage?.Invoke(response["delta"].Value<string>());
                break;
            case "response.audio_transcript.done":
                OnTextDoneMessage?.Invoke(response["transcript"].Value<string>());
                break;
            case "conversation.item.input_audio_transcription.completed":
                Debug.Log("Voice transcript done message received");
                OnVoiceTranscriptDoneMessage?.Invoke(response["transcript"].Value<string>());
                break;
            case "response.done":
                OnResponseDoneMessage?.Invoke(response["response"]["output"].First["content"].First["transcript"]
                    .Value<string>());
                break;
            case "session.created":
            case "session.updated":


            default:
            {
                if (printMessages)
                    Debug.Log("Unknown message: " + message);
                break;
            }
        }
    }

    public void AddAudioToQueue(string audioData)
    {
        audioQueue.Enqueue(audioData);
    }

    private IEnumerator ReceiveMessage()
    {
        while (ws.State == WebSocketState.Open)
        {
            var result = ReceiveWebSocketMessage(ws);
            yield return new WaitUntil(() => result.IsCompleted);
            OnMessage(result.Result);
        }
    }

    public async Task<string> ReceiveWebSocketMessage(WebSocket webSocket, int bufferSize = 1024)
    {
        var buffer = new ArraySegment<byte>(new byte[bufferSize]);
        using var ms = new System.IO.MemoryStream();

        WebSocketReceiveResult result;
        do
        {
            // Receive the WebSocket frame
            result = await webSocket.ReceiveAsync(buffer, CancellationToken.None);

            // Write the frame's data to the memory stream
            ms.Write(buffer.Array, buffer.Offset, result.Count);
        } while (!result.EndOfMessage); // Continue until the entire message is received

        // Convert the message bytes to a string (assumes UTF-8 encoding)
        ms.Seek(0, System.IO.SeekOrigin.Begin);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private IEnumerator SendAsync(string message)
    {
        var buffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(message));
        var result = ws.SendAsync(buffer, WebSocketMessageType.Text, true, CancellationToken.None);
        yield return new WaitUntil(() => result.IsCompleted);
    }

    public void AppendAudioData(string audioData)
    {
        messageQueue.Enqueue(JsonConvert.SerializeObject(
            new
            {
                type = "input_audio_buffer.append",
                audio = audioData
            }
        ));
    }

    public void TTSRequest(string speechInstructions, string textToSay, string model = "gpt-4o-mini-tts",
        string voice = "marin")
    {
        messageQueue.Enqueue(JsonConvert.SerializeObject(
            new
            {
                model,
                input = textToSay,
                voice,
                instructions = speechInstructions,
            }
        ));
    }

    public void CommitAudioData()
    {
        messageQueue.Enqueue(JsonConvert.SerializeObject(
            new
            {
                type = "input_audio_buffer.commit",
            }
        ));
        messageQueue.Enqueue(JsonConvert.SerializeObject(
            new
            {
                type = "response.create",
            }
        ));
    }


    public void CommitAudioAndRequestResponse(string message)
    {
        messageQueue.Enqueue(JsonConvert.SerializeObject(new
        {
            type = "conversation.item.create",
            item = new
            {
                type = "message",
                role = "user",
                content = new[]
                {
                    new
                    {
                        type = "input_text",
                        text = message
                    }
                }
            }
        }));

        messageQueue.Enqueue(JsonConvert.SerializeObject(new { type = "response.create" }));
    }


    private IEnumerator WorkOnMessageQueue()
    {
        while (true)
        {
            if (messageQueue.Count > 0)
            {
                string message = messageQueue.Dequeue();
                yield return StartCoroutine(SendAsync(message));
            }

            yield return null;
        }
    }
}