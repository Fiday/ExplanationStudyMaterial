using DefaultNamespace;
using UnityEngine;
using static System.IO.Directory;

namespace Fidi_Scripts
{
    public class GameManager : GlobalAccessible<GameManager>
    {
        public string RecordPath { get; private set; } = Application.streamingAssetsPath + "/explanation_responses/";
        public string UserJsonPath { get; private set; } = Application.streamingAssetsPath + "/ContextStudy/Explanations/Users";

        protected override void Awake()
        {
            base.Awake();

            // Ensure the record path exists
            if (!Exists(RecordPath))
            {
                CreateDirectory(RecordPath);
            }

            if (!Exists(UserJsonPath))
            {
                CreateDirectory(UserJsonPath);
            }
        }
    }
}