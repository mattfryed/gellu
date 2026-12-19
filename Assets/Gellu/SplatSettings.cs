using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class SplatSettings
    {
        [Tooltip("Rank completed courses starting at 100 goop. Fit Test, preview and out-of-goop results never qualify.")]
        public bool enableHighScores=true;
        [Tooltip("Places on each board. A smaller board trims lower places at the next qualifying save.")]
        [Range(1,10)] public int leaderboardSize=10;
        [Tooltip("Letters to confirm. On timeout, blank positions are filled with dashes.")]
        [Range(1,6)] public int initialsLength=3;
        [Tooltip("Seconds of inactivity before saving the confirmed letters.")]
        [Range(5,60)] public float initialsTimeout=20;
        [Tooltip("Idle seconds after a result or completed entry before returning to the title.")]
        [Range(5,90)] public float resultsTimeout=15;
        [Tooltip("Cycle through the title, champion and gallery when scores are available. Either button starts immediately.")]
        public bool enableAttractMode=true;
        [Tooltip("Seconds on the animated title before showing the leading splat.")]
        [Range(3,60)] public float titleDuration=12;
        [Tooltip("Seconds to showcase the first-place splat and replay its impact.")]
        [Range(2,30)] public float showcaseDuration=6;
        [Tooltip("Seconds to show Best Splats before returning to the title.")]
        [Range(3,60)] public float leaderboardDuration=10;
        [Tooltip("Also rank each run for the named event. Both boards share one initials entry.")]
        public bool enableEventBoard;
        [Tooltip("Each name has its own local scores. Enter a previous name to reopen that event.")]
        public string eventName="EVENT";
        [Tooltip("Override the course seed during an event so everyone plays the same route. Zero keeps normal course selection.")]
        public int fixedEventSeed;
        [Tooltip("Save the finished wall with initials and neon score as the gallery card. New champions also keep an impact replay. Turning this off keeps existing photos.")]
        public bool saveSplatImages=true;

        public int Capacity => Mathf.Clamp(leaderboardSize,1,10);
        public string EventKey => !enableEventBoard ? "" : string.IsNullOrWhiteSpace(eventName) ? "EVENT" : eventName.Trim();
    }
}
