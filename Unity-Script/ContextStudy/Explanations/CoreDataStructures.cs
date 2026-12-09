using System;

namespace ContextStudy.Explanations
{
    public abstract class CoreDataStructures
    {
        public enum IncidentEventType
        {
            NearMiss,
            TrafficViolation,
            SuddenBraking,
            LaneDeparture,
            LaneChange,
            Speeding,
            StoppingAtRedLight,
            Accelerating,
            AmbulanceApproaching,
            PoliceApproaching,
            RoadBlocked,
            SlowingDownForOtherCar,
            Other
        }

        public enum DrivingExperience
        {
            None,
            Low,
            Medium,
            High
        }

        public enum NeedsReassurance
        {
            No,
            Yes
        }


        public enum AiLiteracyLevel
        {
            Low,
            Medium,
            High
        }

        public enum DigitalLiteracyLevel
        {
            Low,
            Medium,
            High
        }
        
        public enum TrafficDensity
        {
            Low,
            High
        }
        

        public enum EventCriticality
        {
            Low,
            High
        }


        public enum RoadType
        {
            Urban,
            Highway,
        }


        public enum ExplanationType
        {
            Causal,
            Contrastive,
            Empathetic,
            Terse
        }
    }
}