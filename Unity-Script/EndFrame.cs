using TMPro;
using UnityEngine;

public class EndFrame : UiPanel<EndFrame>
{
    [SerializeField] private
    TMP_InputField inputField;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    protected override void AddListeners()
    {
        
    }

    protected override void RemoveListeners()
    {
    }
    
    public void SetAndShow(string text)
    {
        inputField.text = text;
        Show();
    }
    

 
}
