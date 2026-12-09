using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    [CreateAssetMenu(fileName = "UserModel", menuName = "Explanations/UserModel", order = 1)]
    public class UserModel : ScriptableObject
    {
        public string participantId;
        public int sessionIndex; // 0..N

        public int age;

        public CoreDataStructures.DrivingExperience drivingExperience;
        public CoreDataStructures.AiLiteracyLevel aiLiteracy;
        public CoreDataStructures.DigitalLiteracyLevel digitalLiteracy;

        public CoreDataStructures.NeedsReassurance needsReassurance;

        [Range(0f, 1f)] public float mentalModelAccuracy; // update per session (0..1)

        //public ExplanationPreferences prefs = new();

        public UserModelHistory history = new();

        public static string ToJson(UserModel userModel)
        {
            return JsonUtility.ToJson(userModel);
        }

        public static UserModel FromJson(string json)
        {
            // create a new instance of UserModel ScriptableObject and populate it with data from json and return it
            UserModel userModel = CreateInstance<UserModel>();
            JsonUtility.FromJsonOverwrite(json, userModel);
            return userModel;
            
        }
    }
}
