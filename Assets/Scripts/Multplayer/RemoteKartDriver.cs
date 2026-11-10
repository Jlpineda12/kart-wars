using System.Collections.Generic;
using UnityEngine;

/// Drives a kart owned by another machine from network snapshots.
/// Snapshots are buffered and played back ~100 ms in the past with
/// interpolation (short extrapolation if packets are late), so remote karts
/// move smoothly. The sphere stays as a kinematic collider so local karts
/// can still bump into it.
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(VehicleController))]
public class RemoteKartDriver : MonoBehaviour
{
    public float interpolationDelay = 0.1f;
    public float maxExtrapolation   = 0.25f;

    public struct Snapshot
    {
        public double  time;
        public Vector3 position;
        public float   yaw;
        public Vector3 velocity;
        public float   steer;
        public byte    flags;
        public byte    driftMode;
    }

    public const byte FlagDrifting = 1, FlagDriftRight = 2, FlagBoosting = 4, FlagSpun = 8, FlagFinished = 16, FlagStar = 32, FlagShield = 64, FlagPit = 128;

    readonly List<Snapshot> buffer = new List<Snapshot>();
    VehicleController vehicle;
    KartIdentity identity;

    void Awake()
    {
        vehicle  = GetComponent<VehicleController>();
        identity = KartIdentity.For(vehicle);
    }

    void OnEnable()
    {
        vehicle.remoteControlled = true;
        vehicle.inputLocked = true;
        if (vehicle.sphere != null)
        {
            vehicle.sphere.isKinematic = true;
            vehicle.sphere.interpolation = RigidbodyInterpolation.None;
        }
        buffer.Clear();
    }

    void OnDisable()
    {
        if (vehicle == null) return;
        vehicle.remoteControlled = false;
        if (vehicle.sphere != null)
        {
            vehicle.sphere.isKinematic = false;
            vehicle.sphere.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    public void Push(Snapshot s, int lap, int nextCheckpoint, float finishTime, float lastLap = 0f, float bestLap = 0f)
    {
        s.time = Time.timeAsDouble;
        if (buffer.Count > 0 && s.time <= buffer[buffer.Count - 1].time) s.time = buffer[buffer.Count - 1].time + 0.001;
        buffer.Add(s);
        if (buffer.Count > 30) buffer.RemoveAt(0);

        var lt = identity.Lap;
        if (lt != null) lt.ApplyRemote(lap, nextCheckpoint, (s.flags & FlagFinished) != 0, finishTime, lastLap, bestLap);
    }

    /// Seconds since the last snapshot (a dropped player's kart stops receiving them).
    public float Silence => buffer.Count == 0 ? 999f : (float)(Time.timeAsDouble - buffer[buffer.Count - 1].time);

    void Update()
    {
        if (buffer.Count == 0 || vehicle.sphere == null) return;
        double renderTime = Time.timeAsDouble - interpolationDelay;

        Snapshot a = buffer[0], b = buffer[0];
        bool found = false;
        for (int i = buffer.Count - 1; i > 0; i--)
        {
            if (buffer[i - 1].time <= renderTime && buffer[i].time >= renderTime)
            {
                a = buffer[i - 1]; b = buffer[i]; found = true;
                break;
            }
        }

        Vector3 pos; float yaw; Snapshot latest;
        if (found)
        {
            float t = (float)((renderTime - a.time) / System.Math.Max(0.0001, b.time - a.time));
            pos = Vector3.Lerp(a.position, b.position, t);
            yaw = Mathf.LerpAngle(a.yaw, b.yaw, t);
            latest = b;
        }
        else
        {
            latest = buffer[buffer.Count - 1];
            float ahead = Mathf.Clamp((float)(renderTime - latest.time), 0f, maxExtrapolation);
            if (renderTime < buffer[0].time) { latest = buffer[0]; ahead = 0f; }
            pos = latest.position + latest.velocity * ahead;
            yaw = latest.yaw;
        }

        vehicle.remoteVelocity = latest.velocity;
        vehicle.sphere.position = pos;
        vehicle.sphere.transform.position = pos;
        vehicle.SetRemoteYaw(yaw);

        if ((latest.flags & FlagStar) != 0)
        {
            var star = GetComponent<KartStar>(); if (star == null) star = gameObject.AddComponent<KartStar>();
            star.SetRemote(true);
        }
        if ((latest.flags & FlagShield) != 0)
        {
            var sh = GetComponent<KartShield>(); if (sh == null) sh = gameObject.AddComponent<KartShield>();
            sh.Raise(2.05f);   // kept alive while the owner reports it
        }

        bool drift = (latest.flags & FlagDrifting) != 0;
        int dir = (latest.flags & FlagDriftRight) != 0 ? 1 : -1;
        vehicle.SetRemoteState(latest.velocity.magnitude * 3.6f, latest.steer, drift, dir, latest.driftMode,
                               (latest.flags & FlagBoosting) != 0, (latest.flags & FlagSpun) != 0);
    }
}
