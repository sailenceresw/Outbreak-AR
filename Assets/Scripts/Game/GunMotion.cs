using UnityEngine;

// How the gun in the player's hands moves: it trails a turn and swings back, rides on footsteps, points at
// what's near the crosshair and kicks when fired. Everything is measured as the player sees it (right, up and
// away from the eye), and nothing here touches the scene, so it's tested without Unity.
//
// A phone's AR camera often runs at 30 frames a second under a 60 frame game, so the view turns on one frame
// and stands still on the next. The motion follows the speed of a turn, evened out, instead of single frames.
public class GunMotion
{
    // what happened since the last frame
    public struct Frame
    {
        // degrees the view turned: right and down are positive
        public float turnYaw, turnPitch;
        // metres the phone moved, along the view's right and forward
        public float moveRight, moveForward;
        // degrees from straight ahead to the zombie the gun should point at; zero for none
        public float leanYaw, leanPitch;
        // 0 held loosely, 1 braced on the sights
        public float steady;
    }

    // degrees: down, right and anticlockwise are positive, as Unity's Euler angles have them
    public float Pitch { get; private set; }
    public float Yaw { get; private set; }
    public float Roll { get; private set; }
    // metres from where the gun rests
    public float Right { get; private set; }
    public float Up { get; private set; }
    public float Forward { get; private set; }

    // short enough that the springs behave the same at any frame rate
    const float StepSeconds = 1f / 240f;
    const float LongestFrame = 0.1f;

    // a turn: degrees and metres of trail for each degree a second
    const float TurnSmoothing = 0.05f;
    const float TrailAngle = 0.06f, MostTrailAngle = 9f;
    const float TrailShift = 0.00012f, MostTrailShift = 0.02f;
    const float TrailRoll = 0.5f;
    // less than fully damped, so the gun swings a little past the middle before it settles
    const float TrailSpring = 13f, TrailDamping = 0.6f;

    // footsteps: metres walked in a full left-right cycle, and the speeds where the bob starts and is full.
    // Slower than that is only the hand shaking.
    const float Stride = 1.4f;
    const float StillSpeed = 0.15f, WalkingSpeed = 1.1f;
    const float WalkSmoothing = 0.12f;
    const float BobSide = 0.007f, BobUp = 0.005f, BobRoll = 1.2f;
    const float SidestepRoll = 5f;

    const float LeanSpring = 9f;
    const float KickSpring = 20f, KickDamping = 0.75f;
    // automatic fire adds up to this much of one shot's kick
    const float MostKick = 1.5f;
    // the muzzle swings more freely than the hand gives, so it dips a little past level before it settles
    const float MuzzleDamping = 0.55f;
    // how quickly each part of a kick arrives: the gun is driven back first, then the muzzle climbs, then it twists
    const float BackArrives = 0.006f, ClimbArrives = 0.012f, TwistArrives = 0.025f;
    // degrees sideways and metres up for each degree the muzzle climbs
    const float KickYaw = 0.25f, KickLift = 0.0006f;

    // a hand is never quite still: slow waves that don't line up, so the drift doesn't visibly repeat
    const float DriftAngle = 0.35f;

    // how heavy the gun is next to the pistol. A heavy gun trails a turn further and is slower to come back.
    float weight = 1f;
    public float Weight
    {
        get => weight;
        set => weight = Mathf.Max(value, 0.5f);
    }

    float turnYawSpeed, turnPitchSpeed, rightSpeed, forwardSpeed;
    float stride, breath, drift;
    Spring trailYaw, trailPitch, shiftRight, shiftUp, sidestep;
    Spring leanYaw, leanPitch;
    Spring kickPitch, kickBack, kickYaw, kickRoll;

    struct Spring
    {
        public float value;
        float speed;
        // the part of a shove that hasn't landed yet
        float arriving;

        public void Step(float target, float stiffness, float damping)
        {
            speed += ((target - value) * stiffness * stiffness - 2f * damping * stiffness * speed) * StepSeconds;
            value += speed * StepSeconds;
        }

        public void Hold(float at)
        {
            value = at;
            speed = 0f;
            arriving = 0f;
        }

        // adds a shove that arrives over the next few hundredths of a second instead of all in one frame,
        // never taking the spring further than most from rest
        public void Shove(float by, float most)
        {
            arriving = Limit(value + arriving + by, most) - value;
        }

        public void Arrive(float seconds)
        {
            float part = arriving * (StepSeconds / seconds);
            value += part;
            arriving -= part;
        }
    }

    // time left over from the last frame, too short for a step of its own
    float unspent;

    public void Advance(float seconds, Frame frame)
    {
        if (seconds <= 0f) return;
        float yawSpeed = frame.turnYaw / seconds, pitchSpeed = frame.turnPitch / seconds;
        float right = frame.moveRight / seconds, forward = frame.moveForward / seconds;

        unspent += Mathf.Min(seconds, LongestFrame);
        while (unspent >= StepSeconds)
        {
            unspent -= StepSeconds;
            Step(yawSpeed, pitchSpeed, right, forward, frame);
        }
        Pose(frame.steady);
    }

    void Step(float yawSpeed, float pitchSpeed, float right, float forward, Frame frame)
    {
        turnYawSpeed += (yawSpeed - turnYawSpeed) * (StepSeconds / TurnSmoothing);
        turnPitchSpeed += (pitchSpeed - turnPitchSpeed) * (StepSeconds / TurnSmoothing);
        rightSpeed += (right - rightSpeed) * (StepSeconds / WalkSmoothing);
        forwardSpeed += (forward - forwardSpeed) * (StepSeconds / WalkSmoothing);

        float slower = 1f / Mathf.Sqrt(weight);
        float trailSpring = TrailSpring * slower, kickSpring = KickSpring * slower;
        float trail = 1f + (weight - 1f) * 0.35f;

        // the gun is left behind by a turn, so it points and sits back towards where the view came from
        trailYaw.Step(Limit(-turnYawSpeed * TrailAngle * trail, MostTrailAngle), trailSpring, TrailDamping);
        trailPitch.Step(Limit(-turnPitchSpeed * TrailAngle * trail, MostTrailAngle), trailSpring, TrailDamping);
        shiftRight.Step(Limit(-turnYawSpeed * TrailShift * trail, MostTrailShift), trailSpring, TrailDamping);
        shiftUp.Step(Limit(turnPitchSpeed * TrailShift * trail, MostTrailShift), trailSpring, TrailDamping);
        // a step to the right tips the gun clockwise
        sidestep.Step(Limit(-rightSpeed * SidestepRoll, SidestepRoll), TrailSpring, 1f);

        leanYaw.Step(frame.leanYaw, LeanSpring, 1f);
        leanPitch.Step(frame.leanPitch, LeanSpring, 1f);

        kickBack.Arrive(BackArrives);
        kickPitch.Arrive(ClimbArrives);
        kickYaw.Arrive(TwistArrives);
        kickRoll.Arrive(TwistArrives);
        kickBack.Step(0f, kickSpring, KickDamping);
        kickPitch.Step(0f, kickSpring, MuzzleDamping);
        kickYaw.Step(0f, kickSpring, MuzzleDamping);
        kickRoll.Step(0f, kickSpring, MuzzleDamping);

        stride = (stride + WalkSpeed * StepSeconds / Stride) % 1f;
        breath = (breath + StepSeconds / 4f) % 1f;
        // one turn in 100 seconds: every wave below fits into it a whole number of times, so the wrap never shows
        drift = (drift + StepSeconds / 100f) % 1f;
    }

    float WalkSpeed
    {
        get
        {
            float speed = Mathf.Sqrt(rightSpeed * rightSpeed + forwardSpeed * forwardSpeed);
            return speed > StillSpeed ? speed : 0f;
        }
    }

    void Pose(float steady)
    {
        const float circle = 2f * Mathf.PI;
        float loose = 1f - 0.75f * steady;
        float walk = Mathf.Clamp((WalkSpeed - StillSpeed) / (WalkingSpeed - StillSpeed), 0f, 1f);
        float side = Mathf.Sin(stride * circle) * walk;
        // two footfalls to every cycle
        float fall = Mathf.Sin(stride * circle * 2f) * walk;
        float breathing = Mathf.Sin(breath * circle);
        float driftYaw = (Mathf.Sin(drift * circle * 17f) * 0.6f + Mathf.Sin(drift * circle * 41f) * 0.4f) * DriftAngle;
        float driftPitch = (Mathf.Sin(drift * circle * 23f) * 0.6f + Mathf.Sin(drift * circle * 53f) * 0.4f) * DriftAngle;
        // the sights have to stay on the crosshair, so a braced gun doesn't lean at all
        float lean = 1f - steady;
        float kick = 1f - 0.35f * steady;

        Pitch = (trailPitch.value + breathing * 0.4f + driftPitch) * loose + leanPitch.value * lean + kickPitch.value * kick;
        Yaw = (trailYaw.value + driftYaw) * loose + leanYaw.value * lean + kickYaw.value * kick;
        Roll = (trailYaw.value * TrailRoll + sidestep.value - side * BobRoll) * loose + kickRoll.value * kick;
        Right = (shiftRight.value + side * BobSide) * loose;
        Up = (shiftUp.value + fall * BobUp + breathing * 0.0012f) * loose - kickPitch.value * KickLift * kick;
        Forward = kickBack.value * kick;
    }

    // a shot: the gun is driven back into the hand, then the muzzle climbs by its recoil and swings to one side.
    // twist, from -1 to 1, makes no two shots alike.
    public void Kick(float recoilAngle, float twist)
    {
        float back = 0.012f + recoilAngle * 0.0014f;
        kickBack.Shove(-back, back * MostKick);
        kickPitch.Shove(-recoilAngle, recoilAngle * MostKick);
        kickYaw.Shove(twist * recoilAngle * KickYaw, recoilAngle * 0.4f);
        kickRoll.Shove(twist * recoilAngle * 0.35f, recoilAngle * 0.5f);
    }

    // the muzzle starts low and comes up: another gun was just drawn
    public void Draw()
    {
        kickPitch.Hold(25f);
        kickBack.Hold(0f);
        kickYaw.Hold(0f);
        kickRoll.Hold(0f);
    }

    static float Limit(float value, float most) => Mathf.Clamp(value, -most, most);
}
