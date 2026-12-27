using InfiniteRoad.Core;
using UnityEngine;

namespace InfiniteRoad.Player
{
    // RunnerAnimator brings the runner to life with fully code-driven ("procedural") animation.
    // It needs no animation files. Every frame it calculates a pose for each situation:
    //   idle (breathing on the start screen), running, jumping, sliding and crashing,
    // and smoothly blends between them. The run cycle follows real sprint mechanics:
    // high knee drive, heel kick-up, opposite arm swing, torso twist and body bob.
    // Cadence (steps per second) rises with speed, just like a real runner.
    [DefaultExecutionOrder(100)] // run after the player has moved this frame
    public class RunnerAnimator : MonoBehaviour
    {
        [Tooltip("The rig (skeleton) to animate.")]
        [SerializeField] private RunnerRig rig;

        [Tooltip("The player whose state (jumping, sliding...) drives the animation.")]
        [SerializeField] private PlayerController player;

        [Header("Run cycle")]
        [Tooltip("Strides per second when standing still (the base of the cadence).")]
        [SerializeField] private float baseCadence = 1.15f;

        [Tooltip("Extra strides per second for every meter per second of speed.")]
        [SerializeField] private float cadencePerSpeed = 0.085f;

        [Header("Blending")]
        [Tooltip("How fast poses blend into each other (higher = snappier).")]
        [SerializeField] private float blendSharpness = 14f;

        // A pose is one rotation (Euler angles in degrees) per joint, plus a pelvis offset
        private class Pose
        {
            public readonly Vector3[] angles = new Vector3[(int)Joint.Count]; // rotation of every joint
            public Vector3 pelvisOffset;                                       // move the whole body (bob, crouch)

            // Sets all angles and the offset back to zero
            public void Clear()
            {
                for (int i = 0; i < angles.Length; i++) angles[i] = Vector3.zero;
                pelvisOffset = Vector3.zero;
            }

            // Blends this pose towards another one by weight (0 = keep this, 1 = become the other)
            public void BlendTowards(Pose other, float weight)
            {
                if (weight <= 0f) return;
                for (int i = 0; i < angles.Length; i++)
                {
                    angles[i] = Vector3.Lerp(angles[i], other.angles[i], weight);
                }
                pelvisOffset = Vector3.Lerp(pelvisOffset, other.pelvisOffset, weight);
            }

            // Shortcut to set one joint's angles
            public void Set(Joint joint, float x, float y = 0f, float z = 0f)
            {
                angles[(int)joint] = new Vector3(x, y, z);
            }
        }

        // One reusable pose object per situation (no garbage created while running)
        private readonly Pose basePose = new Pose();    // idle or run
        private readonly Pose jumpPose = new Pose();
        private readonly Pose slidePose = new Pose();
        private readonly Pose crashPose = new Pose();

        // Position in the run cycle, from 0 to 1 (one full cycle = two steps)
        private float cyclePhase;

        // How much each special pose is currently blended in (0..1)
        private float runWeight;
        private float airWeight;
        private float slideWeight;
        private float crashWeight;

        // Time since the crash, used to play the fall
        private float crashTime;

        // Remaining time of a stumble wobble
        private float stumbleTimer;
        private const float StumbleDuration = 0.45f;

        // Extra dip of the body right after landing, which springs back
        private float landingDip;

        // Which leg leads the jump (+1 = right, -1 = left), chosen at take-off
        private float jumpLeadSide = 1f;

        // The visual body's lean when changing lanes
        private float currentLean;
        private float currentYaw;

        // Start runs once; listen to the player's events
        private void Start()
        {
            if (player == null) return;
            player.Jumped += OnJumped;
            player.Landed += OnLanded;
            player.Stumbled += OnStumbled;
        }

        // OnDestroy: stop listening to events
        private void OnDestroy()
        {
            if (player == null) return;
            player.Jumped -= OnJumped;
            player.Landed -= OnLanded;
            player.Stumbled -= OnStumbled;
        }

        // When the runner jumps: the leg that is currently forward leads the jump
        private void OnJumped()
        {
            jumpLeadSide = Mathf.Sin(cyclePhase * Mathf.PI * 2f) >= 0f ? 1f : -1f;
        }

        // When the runner lands: dip the body a little, like knees absorbing the impact
        private void OnLanded()
        {
            landingDip = 0.09f;
        }

        // When the runner bumps into something from the side: play a short wobble
        private void OnStumbled()
        {
            stumbleTimer = StumbleDuration;
        }

        // LateUpdate runs after all movement each frame; we pose the skeleton here
        private void LateUpdate()
        {
            if (rig == null || !rig.IsBuilt) return;

            float deltaTime = Time.deltaTime;
            GameManager game = GameManager.Instance;
            bool isRunning = game != null && (game.State == GameState.Running || game.State == GameState.Paused);
            float speed = game != null ? game.CurrentSpeed : 0f;

            // ---------- Work out which poses should be visible ----------
            float blend = 1f - Mathf.Exp(-blendSharpness * deltaTime); // frame-rate independent smoothing
            bool isCrashed = player != null && player.IsCrashed;
            bool isAirborne = player != null && !player.IsGrounded && !isCrashed;
            bool isSliding = player != null && player.IsSliding && !isCrashed;

            // Standing still at a road split, waiting for the player to choose: the relaxed standing pose
            bool waiting = game != null && game.WaitingAtFork && !isCrashed;
            runWeight = Mathf.Lerp(runWeight, (isRunning && !waiting) || isCrashed ? 1f : 0f, blend * 0.5f);
            airWeight = Mathf.Lerp(airWeight, isAirborne ? 1f : 0f, blend);
            slideWeight = Mathf.Lerp(slideWeight, isSliding ? 1f : 0f, blend * 1.4f);

            if (isCrashed) crashTime += deltaTime;
            else crashTime = 0f; // standing again (continue after a crash): the next fall starts fresh
            // The crash pose comes in quickly, with an ease-out curve, like a body being thrown
            crashWeight = isCrashed ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(crashTime / 0.45f)) : 0f;

            // ---------- Advance the run cycle ----------
            if (isRunning && !isCrashed)
            {
                float cadence = baseCadence + cadencePerSpeed * speed; // strides per second
                cyclePhase = Mathf.Repeat(cyclePhase + cadence * deltaTime, 1f);
            }

            // ---------- Build each pose ----------
            BuildIdlePose(basePose, Time.time);
            if (runWeight > 0.001f)
            {
                BuildRunPose(jumpPose, cyclePhase, speed); // jumpPose is used as scratch space here
                basePose.BlendTowards(jumpPose, runWeight);
            }

            BuildJumpPose(jumpPose);
            basePose.BlendTowards(jumpPose, airWeight);

            BuildSlidePose(slidePose);
            basePose.BlendTowards(slidePose, slideWeight);

            BuildCrashPose(crashPose);
            basePose.BlendTowards(crashPose, crashWeight);

            // ---------- Small extra motions on top ----------
            AddStumble(basePose, deltaTime);
            landingDip = Mathf.Lerp(landingDip, 0f, 1f - Mathf.Exp(-10f * deltaTime));
            basePose.pelvisOffset.y -= landingDip;

            // ---------- Apply to the skeleton ----------
            ApplyPose(basePose);
            ApplyLaneLean(deltaTime, isCrashed);
        }

        // ------------------------------------------------------------------
        // Poses
        // ------------------------------------------------------------------

        // Standing relaxed and breathing, waiting for the run to start
        private static void BuildIdlePose(Pose pose, float time)
        {
            pose.Clear();
            float breath = Mathf.Sin(time * 1.9f); // slow breathing rhythm
            float sway = Mathf.Sin(time * 0.7f);   // gentle weight shift from foot to foot

            pose.Set(Joint.Pelvis, 0f, 0f, sway * 1.5f);
            pose.Set(Joint.Spine, 2f + breath * 0.6f);
            pose.Set(Joint.Chest, 1f + breath * 1.2f, 0f, -sway * 1.5f);
            pose.Set(Joint.Neck, -1f);
            pose.Set(Joint.Head, -2f, sway * 4f);

            // Arms hang loosely, slightly away from the body, elbows a little bent
            pose.Set(Joint.ShoulderL, 2f + breath, 0f, -7f);
            pose.Set(Joint.ShoulderR, 2f + breath, 0f, 7f);
            pose.Set(Joint.ElbowL, -14f);
            pose.Set(Joint.ElbowR, -14f);

            // Knees soft, ready to go
            pose.Set(Joint.HipL, -4f, 0f, -2f);
            pose.Set(Joint.HipR, -4f, 0f, 2f);
            pose.Set(Joint.KneeL, 7f);
            pose.Set(Joint.KneeR, 7f);
            pose.Set(Joint.AnkleL, -3f);
            pose.Set(Joint.AnkleR, -3f);
            pose.pelvisOffset = new Vector3(0f, -0.012f + breath * 0.003f, 0f);
        }

        // One moment of the sprint cycle. phase goes 0..1 over one stride (two steps).
        private static void BuildRunPose(Pose pose, float phase, float speed)
        {
            pose.Clear();

            // Faster running = bigger movements (from a jog at 6 m/s to a full sprint at 20 m/s)
            float effort = Mathf.Clamp01(Mathf.InverseLerp(6f, 20f, speed) * 0.45f + 0.55f);

            float rightPhase = phase * Mathf.PI * 2f;     // right leg's position in the cycle
            float leftPhase = rightPhase + Mathf.PI;      // left leg is half a cycle behind

            // ---------- Legs ----------
            PoseLeg(pose, Joint.HipR, Joint.KneeR, Joint.AnkleR, rightPhase, effort);
            PoseLeg(pose, Joint.HipL, Joint.KneeL, Joint.AnkleL, leftPhase, effort);

            // ---------- Arms: each arm swings with the OPPOSITE leg ----------
            PoseArm(pose, Joint.ShoulderR, Joint.ElbowR, Joint.WristR, Mathf.Sin(leftPhase), effort, 1f);
            PoseArm(pose, Joint.ShoulderL, Joint.ElbowL, Joint.WristL, Mathf.Sin(rightPhase), effort, -1f);

            // ---------- Torso ----------
            float swing = Mathf.Sin(rightPhase);
            // Hips turn with the forward leg, shoulders turn the other way (counter-rotation)
            pose.Set(Joint.Pelvis, 0f, -7f * effort * swing, 3f * effort * Mathf.Cos(rightPhase));
            pose.Set(Joint.Spine, 7f + 5f * effort, 0f, 0f);  // forward lean of a sprinter
            pose.Set(Joint.Chest, 3f, 11f * effort * swing, 0f);
            pose.Set(Joint.Neck, -4f, -4f * effort * swing, 0f);
            pose.Set(Joint.Head, -6f - 4f * effort, -3f * effort * swing, 0f); // eyes stay on the road

            // Body bob: lowest when a foot is under the body, highest in the flight phase between steps
            float bob = -0.045f * effort - 0.035f * effort * Mathf.Cos(2f * rightPhase);
            pose.pelvisOffset = new Vector3(0f, bob, 0f);
        }

        // Poses one leg during the run cycle.
        // legPhase: sin = +1 when the leg is furthest forward, -1 when furthest back.
        private static void PoseLeg(Pose pose, Joint hip, Joint knee, Joint ankle, float legPhase, float effort)
        {
            float forwardness = Mathf.Sin(legPhase);

            // Thigh swings from about 32 degrees back to about 56 degrees forward (high knee drive)
            float hipAngle = -12f - 44f * effort * forwardness;

            // Knee bends most just after the foot leaves the ground (heel kicks up towards the seat),
            // and is nearly straight when the foot reaches forward to land
            float kick = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(legPhase + 0.35f)), 1.5f);
            float kneeAngle = 16f + 108f * effort * kick;

            // Toes point down when pushing off behind, toes up when reaching forward to land
            float ankleAngle = 6f + 24f * Mathf.Max(0f, -forwardness) - 16f * Mathf.Max(0f, forwardness);

            pose.Set(hip, hipAngle);
            pose.Set(knee, kneeAngle);
            pose.Set(ankle, ankleAngle);
        }

        // Poses one arm during the run cycle.
        // armSwing: +1 = arm furthest forward. side: -1 left, +1 right.
        private static void PoseArm(Pose pose, Joint shoulder, Joint elbow, Joint wrist, float armSwing, float effort, float side)
        {
            // Arm swings forward and back from the shoulder, slightly across the body when forward
            float shoulderPitch = -8f - 42f * effort * armSwing;
            float shoulderRoll = side * (9f - 3f * armSwing);
            float shoulderTwist = side * -6f * Mathf.Max(0f, armSwing);

            // Elbow stays bent at roughly 90 degrees, closing a bit more on the forward swing
            float elbowBend = -(80f + 22f * effort * armSwing);

            pose.Set(shoulder, shoulderPitch, shoulderTwist, shoulderRoll);
            pose.Set(elbow, elbowBend);
            pose.Set(wrist, 0f, 0f, side * -8f);
        }

        // Mid-air: lead knee driven up, trailing leg tucked, arms balancing
        private void BuildJumpPose(Pose pose)
        {
            pose.Clear();
            bool rightLeads = jumpLeadSide > 0f;

            Joint leadHip = rightLeads ? Joint.HipR : Joint.HipL;
            Joint leadKnee = rightLeads ? Joint.KneeR : Joint.KneeL;
            Joint trailHip = rightLeads ? Joint.HipL : Joint.HipR;
            Joint trailKnee = rightLeads ? Joint.KneeL : Joint.KneeR;
            Joint leadShoulder = rightLeads ? Joint.ShoulderL : Joint.ShoulderR; // opposite arm drives forward
            Joint trailShoulder = rightLeads ? Joint.ShoulderR : Joint.ShoulderL;

            pose.Set(leadHip, -78f);
            pose.Set(leadKnee, 85f);
            pose.Set(trailHip, 18f);
            pose.Set(trailKnee, 100f);
            pose.Set(Joint.AnkleL, 18f);
            pose.Set(Joint.AnkleR, 18f);

            float leadSideSign = rightLeads ? -1f : 1f;
            pose.Set(leadShoulder, -70f, 0f, leadSideSign * 14f);
            pose.Set(trailShoulder, 35f, 0f, -leadSideSign * 22f);
            pose.Set(Joint.ElbowL, -85f);
            pose.Set(Joint.ElbowR, -85f);

            pose.Set(Joint.Spine, 14f);
            pose.Set(Joint.Chest, 4f);
            pose.Set(Joint.Head, -12f);
            pose.pelvisOffset = new Vector3(0f, -0.03f, 0f);
        }

        // Baseball-style slide: leaning back, front leg straight out, back leg tucked, one hand trailing
        private void BuildSlidePose(Pose pose)
        {
            pose.Clear();
            float pelvisLift = 0.32f; // pelvis height above the ground while sliding

            pose.Set(Joint.Pelvis, -62f);
            pose.Set(Joint.Spine, 22f);
            pose.Set(Joint.Chest, 10f);
            pose.Set(Joint.Neck, 14f);
            pose.Set(Joint.Head, 16f);

            pose.Set(Joint.HipR, -26f, 0f, 4f);   // leading leg reaches forward along the road
            pose.Set(Joint.KneeR, 6f);
            pose.Set(Joint.AnkleR, -10f);
            pose.Set(Joint.HipL, 8f, 0f, -14f);   // other leg folded underneath
            pose.Set(Joint.KneeL, 105f);
            pose.Set(Joint.AnkleL, 20f);

            pose.Set(Joint.ShoulderR, 30f, 0f, 38f); // right hand trails along the ground for balance
            pose.Set(Joint.ElbowR, -15f);
            pose.Set(Joint.ShoulderL, -55f, 0f, -28f); // left arm forward for balance
            pose.Set(Joint.ElbowL, -70f);

            pose.pelvisOffset = new Vector3(0f, pelvisLift - rig.PelvisHeight, -0.1f);
        }

        // Thrown backwards by the impact, landing on the back with limbs loose
        private void BuildCrashPose(Pose pose)
        {
            pose.Clear();
            pose.Set(Joint.Pelvis, -78f, 6f, 4f);
            pose.Set(Joint.Spine, -6f);
            pose.Set(Joint.Chest, -4f, -8f, 0f);
            pose.Set(Joint.Neck, 12f);
            pose.Set(Joint.Head, 18f, 14f, 0f);

            pose.Set(Joint.ShoulderL, -95f, 0f, -55f);
            pose.Set(Joint.ShoulderR, -70f, 0f, 62f);
            pose.Set(Joint.ElbowL, -35f);
            pose.Set(Joint.ElbowR, -20f);

            pose.Set(Joint.HipL, -38f, 0f, -8f);
            pose.Set(Joint.HipR, -18f, 0f, 10f);
            pose.Set(Joint.KneeL, 55f);
            pose.Set(Joint.KneeR, 25f);
            pose.Set(Joint.AnkleL, 20f);
            pose.Set(Joint.AnkleR, 25f);

            pose.pelvisOffset = new Vector3(0f, 0.14f - rig.PelvisHeight, -0.35f);
        }

        // Adds a short wobble (arms out, body jolted) after a side bump
        private void AddStumble(Pose pose, float deltaTime)
        {
            if (stumbleTimer <= 0f) return;
            stumbleTimer -= deltaTime;

            float t = 1f - stumbleTimer / StumbleDuration;         // 0..1 through the stumble
            float strength = Mathf.Sin(t * Mathf.PI);               // rises then falls
            float shake = Mathf.Sin(t * Mathf.PI * 6f) * strength;  // quick wobble

            AddAngles(pose, Joint.Chest, new Vector3(-14f * strength, 0f, 10f * shake));
            AddAngles(pose, Joint.Head, new Vector3(8f * strength, 12f * shake, 0f));
            AddAngles(pose, Joint.ShoulderL, new Vector3(-20f * strength, 0f, -40f * strength));
            AddAngles(pose, Joint.ShoulderR, new Vector3(-20f * strength, 0f, 40f * strength));
        }

        // Adds extra rotation to one joint of a pose
        private static void AddAngles(Pose pose, Joint joint, Vector3 extra)
        {
            pose.angles[(int)joint] += extra;
        }

        // ------------------------------------------------------------------
        // Applying
        // ------------------------------------------------------------------

        // Writes the pose into the skeleton's joints
        private void ApplyPose(Pose pose)
        {
            for (int i = 0; i < (int)Joint.Count; i++)
            {
                rig.GetJoint((Joint)i).localRotation = Quaternion.Euler(pose.angles[i]);
            }
            rig.GetJoint(Joint.Pelvis).localPosition = new Vector3(0f, rig.PelvisHeight, 0f) + pose.pelvisOffset;
        }

        // Leans the whole body into lane changes (like a real runner cutting sideways)
        private void ApplyLaneLean(float deltaTime, bool isCrashed)
        {
            float sideways = player != null && !isCrashed ? player.LateralVelocity : 0f;
            float targetLean = Mathf.Clamp(-sideways * 2.4f, -14f, 14f); // degrees of roll
            float targetYaw = Mathf.Clamp(sideways * 2.8f, -16f, 16f);   // degrees of turn
            float smoothing = 1f - Mathf.Exp(-12f * deltaTime);
            currentLean = Mathf.Lerp(currentLean, targetLean, smoothing);
            currentYaw = Mathf.Lerp(currentYaw, targetYaw, smoothing);
            transform.localRotation = Quaternion.Euler(0f, currentYaw, currentLean);
        }

        // Lets the editor preview pose the runner mid-stride without playing the game
        public void PreviewRunPose(float phase, float speed)
        {
            if (rig == null) return;
            BuildRunPose(basePose, phase, speed);
            ApplyPose(basePose);
        }
    }
}
