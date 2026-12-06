namespace Luna.Core.Models;

/// <summary>
/// Flight phases for the Luna rocket / model satellite mission profile (ECSS-E-ST-40C ICD).
/// </summary>
public enum SatelliteState
{
    Boot = 0,
    Idle = 1,
    Ascent = 2,
    ModelDescent = 3,
    Separation = 4,
    PayloadDescent = 5,
    Recovery = 6
}
