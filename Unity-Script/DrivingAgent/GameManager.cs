using DefaultNamespace;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DrivingAgent
{
    public class GameManager : GlobalAccessible<GameManager>
    {
        public void ReloadScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void QuitApplication()
        {
            Application.Quit();
        }
        
        
        
        
    }
}