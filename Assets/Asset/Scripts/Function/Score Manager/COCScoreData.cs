using System;

[Serializable]
public class COCScoreData
{
    public bool       isPlayed;
    public Difficulty difficulty;
    public float      performancePts;
    public float      accuracyPts;
    public float      timePts;      // -1f = N/A (Normal difficulty)
    public float      totalPts;
    public float      elapsedSeconds;
    public DateTime   completionDateTime; // PST (UTC+8) snapshot at save time
}

public enum Difficulty { Normal, Hard }
