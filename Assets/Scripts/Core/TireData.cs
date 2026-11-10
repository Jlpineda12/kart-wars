using UnityEngine;

[CreateAssetMenu(fileName = "TireData", menuName = "Scriptable Objects/TireData")]
public class TireData : ScriptableObject
{
    [Header("Identificación")]
    public string tireName;
    public Color tireColor; // Rojo = Soft, Amarillo = Medium, Blanco = Hard

    [Header("Grip")]
    public float gripMultiplier = 1f;        // Multiplicador del Stiffness del WheelCollider
    public float sidewaysGrip = 1f;

    [Header("Desgaste")]
    public float wearRate = 0.01f;           // Qué tan rápido se desgasta (0-1 por segundo)
    public float minGripAtFullWear = 0.4f;   // Grip mínimo cuando está 100% desgastada

    [Header("Temperatura")]
    public float optimalTempMin = 60f;       // Temperatura óptima mínima (°C)
    public float optimalTempMax = 100f;      // Temperatura óptima máxima (°C)
    public float heatingRate = 2f;           // Grados por segundo en uso
    public float coolingRate = 1f;           // Grados por segundo sin uso

}
