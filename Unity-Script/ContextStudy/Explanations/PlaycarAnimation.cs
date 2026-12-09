using UnityEngine;

public class PlaycarAnimation : MonoBehaviour
{
    Animator animator;
    
    private void Start()
    {
        animator = GetComponent<Animator>();
    }
    
    public void PlayAnimation()
    {
        animator.Play("CarAnimation");
    }
    
    
    
}
