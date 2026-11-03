using ContextStudy.Explanations.ScriptableObjects;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class UserModelUpdater : MonoBehaviour
    {
        public void ApplyRating(
            UserModel user,
            EnvironmentContext env,
            IncidentEvent incident,
            ExplanationResponse resp,
            ExplanationRating rating)
        {
            // Update preferences (simple EMA)
            const float a = 0.2f; // learning rate

            /*
            if (rating.wantedMoreDetail) user.prefs.verbosityPreference = Mathf.Clamp01(user.prefs.verbosityPreference + a);
            if (rating.wantedLessTechnical) user.prefs.technicalityPreference = Mathf.Clamp01(user.prefs.technicalityPreference - a);
            if (rating.wantedMoreEmpathy) user.prefs.empathyPreference = Mathf.Clamp01(user.prefs.empathyPreference + a);

            // Update explanation type weights (reinforce preferred)
            ReinforceType(user.prefs, rating.preferredType, a);

            // Emotional / attentiveness can be updated from separate measures
            // (here: crude example based on low clarity/usefulness)
            if (rating.clarity <= 2 || rating.usefulness <= 2)
            {
                //user.attentiveness = CoreDataStructures.AttentivenessLevel.Low;
            }*/

            // mentalModelAccuracy typically updated from end-of-session test, not per event
        }

        private void ReinforceType(ExplanationPreferences prefs, CoreDataStructures.ExplanationType type, float a)
        {
            // small bump to the chosen type weight
            void Bump(ref float w) { w = Mathf.Clamp01(w + a); }
            switch (type)
            {
                case CoreDataStructures.ExplanationType.Causal: Bump(ref prefs.wCausal); break;
                case CoreDataStructures.ExplanationType.Contrastive: Bump(ref prefs.wContrastive); break;
                case CoreDataStructures.ExplanationType.Empathetic: Bump(ref prefs.wEmpathetic); break;
                case CoreDataStructures.ExplanationType.Terse: Bump(ref prefs.wTerse); break;
            }

            // normalize
            float sum = prefs.wCausal + prefs.wContrastive + prefs.wEmpathetic + prefs.wTerse;
            prefs.wCausal /= sum; prefs.wContrastive /= sum; prefs.wEmpathetic /= sum; prefs.wTerse /= sum;
        }
    }
}