using BrainFrameWork;
using UnityEngine;

public sealed class TrafficBrainWrapper : MonoBehaviour
{
    [SerializeField] private AIFVehicleAgent target;
    [SerializeField, Min(0.2f)] private float sampleInterval = 1f;

    private BrainScope<(DrivingMode mode, float speed), string> monitor;
    private float nextSampleTime;

    public BrainReport<string> LastReport { get; private set; }

    private void Awake()
    {
        monitor = new BrainRuntime()
            .CreateScope<(DrivingMode mode, float speed), string>("traffic-monitor");

        monitor.RegisterBrain("normal",
            observation => $"{observation.mode}, {observation.speed:F1} m/s");

        monitor.RegisterBrain("caution",
            observation => $"{observation.mode}, {observation.speed:F1} m/s");

        monitor.RegisterSelector((observation, _) =>
            observation.mode == DrivingMode.ActiveEvasion ||
            observation.mode == DrivingMode.SafeYielding ||
            observation.mode == DrivingMode.EmergencyShield
                ? "caution"
                : "normal");
    }

    private void LateUpdate()
    {
        if (Time.time < nextSampleTime)
            return;

        nextSampleTime = Time.time + sampleInterval;

        if (target == null)
            target = FindAnyObjectByType<AIFVehicleAgent>();

        if (target == null)
            return;

        LastReport = monitor.Step((target.CurrentDrivingMode, target.CurrentSpeed));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<
    AIFVehicleAgent,
    BrainScope<PolicyInput, (DrivingMode mode, float accel, float steer)>>
    PolicyScopes = new();

    private struct PolicyInput
    {
        public float Speed;
        public float Gap;
        public float RelativeSpeed;
        public float TargetSpeed;
        public float RoadOffset;
        public float DistanceLeft;
        public float DistanceRight;
        public bool LeaderBraking;
        public bool PedestrianAhead;
    }

    public static (DrivingMode mode, float accel, float steer) Decide(
        AIFVehicleAgent agent,
        float speed, float gap, float relativeSpeed, float targetSpeed,
        float roadOffset, float distanceLeft, float distanceRight,
        bool leaderBraking, bool pedestrianAhead)
    {
        var scope = PolicyScopes.GetValue(agent, CreatePolicyScope);


        return scope.Step(new PolicyInput
        {
            Speed = speed,
            Gap = gap,
            RelativeSpeed = relativeSpeed,
            TargetSpeed = targetSpeed,
            RoadOffset = roadOffset,
            DistanceLeft = distanceLeft,
            DistanceRight = distanceRight,
            LeaderBraking = leaderBraking,
            PedestrianAhead = pedestrianAhead
        }).Result;
    }

    private static BrainScope<PolicyInput, (DrivingMode mode, float accel, float steer)>
        CreatePolicyScope(AIFVehicleAgent agent)
    {
        var scope = new BrainRuntime()
            .CreateScope<PolicyInput, (DrivingMode mode, float accel, float steer)>(
                $"vehicle-{agent.GetEntityId()}");

        scope.RegisterBrain("existing-policy", input => agent.PredictAIPolicy(
            input.Speed, input.Gap, input.RelativeSpeed, input.TargetSpeed,
            input.RoadOffset, input.DistanceLeft, input.DistanceRight,
            input.LeaderBraking, input.PedestrianAhead));

        

        return scope;
    }
}