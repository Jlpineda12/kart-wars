using UnityEngine;

public class CheckpointManager : MonoBehaviour
{
    public static CheckpointManager Instance;

    [HideInInspector] public Checkpoint[] checkpoints;

    void Awake()
    {
        Instance = this;

        // Auto-registrar los hijos en orden de jerarquía
        checkpoints = GetComponentsInChildren<Checkpoint>();
        for (int i = 0; i < checkpoints.Length; i++)
            checkpoints[i].index = i;
    }

    public int Total => checkpoints.Length;
}