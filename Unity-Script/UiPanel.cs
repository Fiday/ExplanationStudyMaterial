using DefaultNamespace;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public abstract class UiPanel<T> : GlobalAccessible<T> where T : UiPanel<T>
{
    [SerializeField] private bool initializeOnStart = false;

    protected CanvasGroup canvas;

    public void Start()
    {
        if (initializeOnStart)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    public virtual void Show()
    {
        canvas.alpha = 1;
        canvas.blocksRaycasts = true;
        canvas.interactable = true;

        AddListeners();
    }

    public virtual void Hide()
    {
        canvas.alpha = 0;
        canvas.blocksRaycasts = false;
        canvas.interactable = false;
        
        RemoveListeners();
    }

    private new void Awake()
    {
        base.Awake();
        canvas = GetComponent<CanvasGroup>();
    }
    
    public virtual void ToggleVisibility()
    {
        if (canvas.alpha > 0)
        {
            Hide();
        }
        else
        {
            Show();
        }
    }

    protected abstract void AddListeners();

    protected abstract void RemoveListeners();
}