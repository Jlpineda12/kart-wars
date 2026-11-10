using System;
using UnityEngine;

/// Lap counting (checkpoints), lap times, race progress for live positions
/// and wrong-way detection. Lives on the kart's sphere collider.
public class LapTracker : MonoBehaviour
{
    [Header("Audio")]
    public AudioClip lapClip;
    public AudioClip finishClip;
    public AudioClip lastLapClip;

    [HideInInspector] public int  currentLap = 0;
    [HideInInspector] public int  nextCheckpoint = 0;
    [HideInInspector] public bool finished = false;

    [HideInInspector] public float currentLapTime;
    [HideInInspector] public float lastLapTime;
    [HideInInspector] public float bestLapTime;
    [HideInInspector] public float finishTime;
    [HideInInspector] public int   finishPosition;
    [HideInInspector] public bool  isGoingWrongWay;

    public event Action<LapTracker, int> OnLapCompleted;   // lap number just completed (1-based)

    public float DistanceAlongPath { get; private set; }
    public VehicleController Vehicle { get; private set; }

    AudioSource audioSource;
    int   pathHint = -1;
    float wrongWayTimer;

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (transform.parent != null)
            foreach (var v in transform.parent.GetComponentsInChildren<VehicleController>(true))
                if (v.sphere != null && v.sphere.gameObject == gameObject) { Vehicle = v; break; }
        if (Vehicle == null)
            foreach (var v in FindObjectsByType<VehicleController>())
                if (v.sphere != null && v.sphere.gameObject == gameObject) { Vehicle = v; break; }
    }

    KartIdentity Identity => Vehicle != null ? KartIdentity.For(Vehicle) : null;

    void Update()
    {
        var path = AIWaypointPath.Get();
        if (path == null || path.Count < 2) return;

        DistanceAlongPath = path.Project(transform.position, ref pathHint, out _, out Vector3 tangent);

        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.state == RaceState.Racing;
        if (racing && !finished) currentLapTime += Time.deltaTime;

        // Wrong way: moving against the racing line for a while
        if (racing && !finished && Vehicle != null && Vehicle.sphere != null)
        {
            Vector3 v = Vehicle.sphere.linearVelocity; v.y = 0f;
            Vector3 heading = v.magnitude > 2f ? v.normalized : Vehicle.transform.forward;
            float angle = Vector3.Angle(heading, path.GetTangentAtDistance(DistanceAlongPath));
            wrongWayTimer = angle > 110f ? wrongWayTimer + Time.deltaTime : 0f;
            isGoingWrongWay = wrongWayTimer > 1.2f;
        }
        else
        {
            isGoingWrongWay = false;
            wrongWayTimer = 0f;
        }
    }

    public void PassCheckpoint(int index)
    {
        var id = Identity;
        if (id != null && !id.isLocal) return;       // remote karts report laps over the network
        if (finished) return;
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) return;
        // Tolerate exactly one missed checkpoint (a respawn / rescue can drop a kart
        // just past one); otherwise the lap would never count and the race never ends.
        int total = CheckpointManager.Instance != null ? CheckpointManager.Instance.Total : 1;
        if (index != nextCheckpoint)
        {
            if (index == nextCheckpoint + 1 && index < total) nextCheckpoint = index;
            else return;
        }

        nextCheckpoint++;
        if (nextCheckpoint < CheckpointManager.Instance.Total) return;

        // Lap completed
        nextCheckpoint = 0;
        currentLap++;
        lastLapTime = currentLapTime;
        if (bestLapTime <= 0f || lastLapTime < bestLapTime) bestLapTime = lastLapTime;
        currentLapTime = 0f;

        bool playSounds = id == null || id.IsLocalHuman;

        if (currentLap >= rm.totalLaps)
        {
            finished = true;
            finishTime = rm.RaceClock;
            if (playSounds && finishClip != null) audioSource.PlayOneShot(finishClip, 1f);
            rm.NotifyFinished(this);
        }
        else if (playSounds)
        {
            AudioClip clip = currentLap == rm.totalLaps - 1 && lastLapClip != null ? lastLapClip : lapClip;
            if (clip != null) audioSource.PlayOneShot(clip, 0.85f);
        }
        OnLapCompleted?.Invoke(this, currentLap);
    }

    /// Online rejoin: lap state restored from the host's copy of this kart.
    public void Restore(int lap, int next, float lapTime, float best)
    {
        currentLap = lap; nextCheckpoint = next; currentLapTime = lapTime;
        bestLapTime = best; lastLapTime = 0f;
        finished = false; finishTime = 0f; finishPosition = 0;
        pathHint = -1;
    }

    /// Progress score used to rank karts: laps * track length + metres into the lap.
    public float GetRaceProgressScore()
    {
        var path = AIWaypointPath.Get();
        var rm = RaceManager.Instance;
        if (path == null || rm == null) return currentLap * 100000f + nextCheckpoint * 1000f;

        float L = path.TotalLength;
        float into = Mathf.Repeat(DistanceAlongPath - rm.FinishLineDistance, L);
        // Still behind the finish line at the start of this lap (e.g. grid behind the line)
        if (nextCheckpoint == 0 && into > L * 0.5f) into -= L;
        return currentLap * L + into;
    }

    public void ResetRace()
    {
        currentLap = 0;
        nextCheckpoint = 0;
        finished = false;
        currentLapTime = lastLapTime = bestLapTime = finishTime = 0f;
        finishPosition = 0;
        isGoingWrongWay = false;
        wrongWayTimer = 0f;
        pathHint = -1;
    }

    /// Relay driver change: this kart continues the team's race.
    public void TakeOver(int lap, int next, float lapTime, float best)
    {
        currentLap = lap;
        nextCheckpoint = next;
        currentLapTime = lapTime;
        if (best > 0f && (bestLapTime <= 0f || best < bestLapTime)) bestLapTime = best;
        finished = false;
        pathHint = -1;
    }

    /// Lap state received from the kart's owner in online play.
    public void ApplyRemote(int lap, int next, bool fin, float finTime, float lastLap = 0f, float bestLap = 0f)
    {
        bool justFinished = fin && !finished;
        // The owner's own lap times: every machine shows the same laps and the same fastest lap
        if (lastLap > 0f) lastLapTime = lastLap;
        if (bestLap > 0f) bestLapTime = bestLap;
        if (lap > currentLap) { currentLapTime = 0f; OnLapCompleted?.Invoke(this, lap); }
        currentLap = lap;
        nextCheckpoint = next;
        finished = fin;
        if (justFinished)
        {
            finishTime = finTime;
            RaceManager.Instance?.NotifyFinished(this);
        }
    }
}
