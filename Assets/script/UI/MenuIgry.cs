using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using G29 = LogitechG29.Runtime.LogitechG29;

public sealed class MenuIgry : MonoBehaviour
{
    enum Screen { Start, Pause, Results }

    const string RaceScene = "map1";
    const string MenuScene = "start scence";

    [SerializeField] Screen screen;
    [SerializeField] ForestRace race;
    [SerializeField] GameObject pausePanel;
    [SerializeField] Button resumeButton;
    [Header("Race results")]
    [SerializeField] Button retry, menu;
    [SerializeField] Text resultTitle, resultTime, recordLabel, recordTime, resultScore;
    [SerializeField] string finishTitle = "финиш", crashTitle = "а все";
    [SerializeField] string bestLabel = "рекорд", newBestLabel = "новый рекорд";
    MoveDirection lastDirection;
    bool loading;

    public void ShowResults(ForestRace finishedRace, int score)
    {
        resultTitle.text = finishedRace.Completed ? finishTitle : crashTitle;
        resultTime.text = Format(finishedRace.Elapsed);
        recordLabel.text = finishedRace.NewRecord ? newBestLabel : bestLabel;
        recordTime.text = finishedRace.BestTime > 0 ? Format(finishedRace.BestTime) : "—";
        resultScore.text = score.ToString();
        gameObject.SetActive(true);

        var events = EventSystem.current;
        if (!events) return;
        events.firstSelectedGameObject = retry.gameObject;
        events.SetSelectedGameObject(retry.gameObject);
    }

    void Update()
    {
        if (screen != Screen.Pause) Navigate();
    }

    void LateUpdate()
    {
        if (screen != Screen.Pause) return;
        bool paused = race.Paused;
        if (pausePanel.activeSelf != paused)
        {
            pausePanel.SetActive(paused);
            lastDirection = MoveDirection.None;
            if (paused) resumeButton.Select();
        }

        if (paused) Navigate();
    }

    void OnDisable() => lastDirection = MoveDirection.None;

    void Navigate()
    {
        var events = EventSystem.current;
        if (loading || !events) return;

        var wheel = InputSystem.GetDevice<G29>();
        Vector2 hat = wheel != null && wheel.enabled ? wheel.HatSwitch.ReadValue() : Vector2.zero;
        MoveDirection direction = ReadDirection(hat);
        if (direction == lastDirection) return;
        lastDirection = direction;
        if (direction == MoveDirection.None) return;

        if (screen == Screen.Results)
        {
            (direction == MoveDirection.Up ? retry : menu).Select();
            return;
        }

        var selected = events.currentSelectedGameObject;
        if (screen == Screen.Pause && (!selected || !selected.transform.IsChildOf(pausePanel.transform)))
        {
            resumeButton.Select();
            return;
        }
        if (!selected)
        {
            events.SetSelectedGameObject(events.firstSelectedGameObject);
            return;
        }

        var axis = new AxisEventData(events) { moveDir = direction };
        ExecuteEvents.Execute(selected, axis, ExecuteEvents.moveHandler);
    }

    MoveDirection ReadDirection(Vector2 hat)
    {
        if (hat.y > 0.5f) return MoveDirection.Up;
        if (hat.y < -0.5f) return MoveDirection.Down;
        if (hat.x < -0.5f) return screen == Screen.Start ? MoveDirection.Left : MoveDirection.Up;
        if (hat.x > 0.5f) return screen == Screen.Start ? MoveDirection.Right : MoveDirection.Down;
        return MoveDirection.None;
    }

    public void StartGame() => Load(RaceScene);

    public void ExitGame()
    {
        if (!Application.isPlaying) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void RestartRace() => Load(gameObject.scene.name);
    public void ExitToMenu() => Load(MenuScene);

    void Load(string scene)
    {
        if (!Application.isPlaying || loading || (screen == Screen.Pause && !race.Paused) ||
            !Application.CanStreamedLevelBeLoaded(scene)) return;
        loading = SceneManager.LoadSceneAsync(scene) != null;
    }

    static string Format(float seconds) => System.TimeSpan.FromSeconds(seconds).ToString(@"m\:ss\.fff");
}
