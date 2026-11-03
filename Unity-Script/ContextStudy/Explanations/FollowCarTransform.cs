using UnityEngine;

namespace ContextStudy.Explanations
{
    public class FollowCarTransform : MonoBehaviour
    {
        public Transform carTransform;
        
        // Update is called once per frame
        private void Update()
        {
            // allways lerp the position of the object above the car, so that it follows the car smoothly and look at the car
            transform.position = Vector3.Lerp(transform.position, carTransform.position + Vector3.up * 15f, Time.deltaTime * 5f);
            
            // unly lerp the y rotation of the object to look at the car, so that it only rotates around the y axis and not around 
            transform.eulerAngles = new Vector3(transform.eulerAngles.x, Mathf.LerpAngle(transform.eulerAngles.y, Quaternion.LookRotation(carTransform.position - transform.position).eulerAngles.y, Time.deltaTime * 5f), transform.eulerAngles.z);
            transform.LookAt(carTransform);
            
        }
    }
}