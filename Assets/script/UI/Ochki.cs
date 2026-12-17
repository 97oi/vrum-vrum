using UnityEngine;
using UnityEngine.UI;

public class Ochki : MonoBehaviour
{
    [Header("Scoring")]
    [SerializeField, Min(0)] int positivePoints = 100, negativePenalty = 50;
    public int positiveCollected, score, mistakes;
    public bool finished;

    [Header("Race UI")]
    [SerializeField] ForestRace race;
    [SerializeField] Canvas dashboard, scoreCanvas;
    [SerializeField] Text dashTime, dashScore, dashHealth, dashStatus, scoreText;
    [SerializeField] MenuIgry results;

    [Header("Pixel transition")]
    [SerializeField, Range(0f, 1f)] float pauseSpread = 0.7f, finishSpread = 0.85f, crashSpread = 1f;
    [SerializeField, Min(0.1f)] float spreadSpeed = 2.8f;

    static readonly int PixelSpread = Shader.PropertyToID("_RacePixelSpread");
    float pixelSpread;
    int shownScore = int.MinValue, shownSeconds = -1, shownHealth = -1;
    int shownCountdown = -1, shownCheckpoints = -1;
    string shownMessage;

    void LateUpdate()
    {
        if (!race) return;
        UpdatePixelTransition();

        dashboard.enabled = !race.Ended;
        int countdown = race.CountdownSeconds;
        scoreCanvas.enabled = !race.Ended && !race.Paused && countdown > 0;
        if (race.Ended)
        {
            if (!results.gameObject.activeSelf) results.ShowResults(race, score);
            return;
        }

        if (countdown > 0 && countdown != shownCountdown)
        {
            scoreText.text = countdown.ToString();
            shownCountdown = countdown;
        }
        UpdateDashboard();
    }

    void UpdateDashboard()
    {
        int seconds = Mathf.FloorToInt(race.Elapsed);
        if (seconds != shownSeconds)
        {
            shownSeconds = seconds;
            dashTime.text = $"{seconds / 60}:{seconds % 60:00}";
        }
        if (score != shownScore)
        {
            shownScore = score;
            dashScore.text = score.ToString();
        }
        if (race.Health != shownHealth)
        {
            shownHealth = race.Health;
            dashHealth.text = $"{shownHealth}%";
        }

        string message = race.StatusMessage;
        int checkpoints = race.PassedCheckpoints;
        if (message != shownMessage || checkpoints != shownCheckpoints)
        {
            shownMessage = message;
            shownCheckpoints = checkpoints;
            dashStatus.text = message ?? race.Progress;
        }
    }

    void UpdatePixelTransition()
    {
        float target = race.Ended ? (race.Completed ? finishSpread : crashSpread) : race.Paused ? pauseSpread : 0f;
        if (pixelSpread == target) return;
        pixelSpread = Mathf.MoveTowards(pixelSpread, target, Time.unscaledDeltaTime * spreadSpeed);
        Shader.SetGlobalFloat(PixelSpread, pixelSpread);
    }

    void OnDestroy()
    {
        if (race) Shader.SetGlobalFloat(PixelSpread, 0f);
    }

    public void Collect(IngredientKind kind)
    {
        if (finished) return;
        if (kind == IngredientKind.Positive)
        {
            score += positivePoints;
            positiveCollected++;
        }
        else
        {
            score -= negativePenalty;
            mistakes++;
        }
    }
}
