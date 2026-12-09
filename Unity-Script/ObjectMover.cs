using DataSaver;
using UnityEngine;
using UnityEngine.UI;

public class ObjectMover : MonoBehaviour
{
    
    [SerializeField] private float lerpSpeed = 7f;
    private Vector3 targetPosition;
    private bool isLerping = false;
    
    void Update()
    {
        if (isLerping)
        {
            var rt = (RectTransform)transform;
            rt.position = Vector3.Lerp(rt.position, targetPosition, Time.deltaTime * lerpSpeed);
            if (Vector3.Distance(rt.position, targetPosition) < 0.1f)
            {
                rt.position = targetPosition;
                isLerping = false;
            }
        }
    }
    
    public void Move(float x, float y)
    {
        var rt = (RectTransform)transform;
        if (x < 0 || x > Screen.width || y < 0 || y > Screen.height)
        {
            // out of screen, hide object
            rt.gameObject.SetActive(false);
        }
        else
        {
            rt.gameObject.SetActive(true);
            rt.position = new Vector3(x, y, rt.position.z);
        }
    }
    
    public void Move(Vector2 pos)
    {
        Move(pos.x, pos.y);
    }
    
    public void LerpTo(float x, float y)
    {
        var rt = (RectTransform)transform;
        if (x < 0 || x > Screen.width || y < 0 || y > Screen.height)
        {
            // out of screen, hide object
            rt.gameObject.SetActive(false);
            isLerping = false;
        }
        else
        {
            rt.gameObject.SetActive(true);
            targetPosition = new Vector3(x, y, rt.position.z);
            isLerping = true;
        }
    }
    
    public void LerpTo(Vector2 pos)
    {
        LerpTo(pos.x, pos.y);
    }
    
}