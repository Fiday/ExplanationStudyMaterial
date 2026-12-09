using System;
using System.Collections;
using System.Collections.Generic;
using DefaultNamespace;
using UnityEngine;
using UnityEngine.UI;

public class InfoTextManager : GlobalAccessible<InfoTextManager>
{
    private Dictionary<Guid, GameObject> infoTextObjects = new();

    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform content;
    [SerializeField] private VerticalLayoutGroup layoutGroup;

    [SerializeField] private GameObject infoTextPrefab;

    [SerializeField] private Color defaultTextColor = Color.white;
    [SerializeField] private Color warningTextColor = Color.yellow;
    [SerializeField] private Color errorTextColor = Color.red;
    
    private Coroutine layoutUpdateCoroutine;

    public void DisplayInfoText(string text, int type = 0, float delay = 2f)
    {
        Guid id = Guid.NewGuid();
        GameObject infoTextObject = Instantiate(infoTextPrefab, transform);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        
        if (layoutUpdateCoroutine == null)
        {
            layoutUpdateCoroutine = StartCoroutine(UpdateLayout());
        }

        infoTextObjects[id] = infoTextObject;

        StartCoroutine(ShowInfoText(id, text, type, delay));
    }

    public IEnumerator UpdateLayout()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }
    }


    private IEnumerator ShowInfoText(Guid id, string text, int type, float delay)
    {
        infoTextObjects.TryGetValue(id, out GameObject infoTextObject);
        if (infoTextObject == null)
        {
            infoTextObject = Instantiate(infoTextPrefab, this.transform);
            infoTextObjects[id] = infoTextObject;
        }

        TMPro.TextMeshProUGUI infoText = infoTextObject.GetComponent<TMPro.TextMeshProUGUI>();

        infoText.color = type switch
        {
            0 => defaultTextColor,
            1 => warningTextColor,
            2 => errorTextColor,
            _ => defaultTextColor
        };

        infoText.text = text;
        CanvasGroup cg = infoText.GetComponent<CanvasGroup>();
        cg.alpha = 1f;

        yield return new WaitForSeconds(delay);

        float timeElapsed = 0f;
        while (timeElapsed < delay)
        {
            timeElapsed += Time.deltaTime;
            cg.alpha = Mathf.Lerp(1f, 0f, timeElapsed / delay);
            yield return null;
        }

        cg.alpha = 0f;

        infoTextObjects.TryGetValue(id, out GameObject objToRemove);
        if (objToRemove)
        {
            infoTextObjects.Remove(id);
            DestroyImmediate(objToRemove);
            
            if (infoTextObjects.Count == 0 && layoutUpdateCoroutine != null)
            {
                StopCoroutine(layoutUpdateCoroutine);
                layoutUpdateCoroutine = null;
            }
            
        }
    }
}