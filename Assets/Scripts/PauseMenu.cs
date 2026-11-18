using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pause menu: Esc (or gamepad Start) pauses during a fight, with Resume, Restart, Main Menu and Quit.
/// Also pauses automatically if the mouse gets freed (Esc in a browser) or the window loses focus,
/// so WebGL players can always get back in by clicking Resume.
/// Added automatically by GameHUD; nothing to set up.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Tooltip("Scene loaded by the Main Menu button.")]
    public string mainMenuScene = "DrakesAWESOMEScene";
    [Tooltip("Pause when the mouse stops being captured (e.g. Esc in a browser).")]
    public bool pauseWhenMouseFreed = true;
    [Tooltip("Pause when the game window loses focus (alt-tab, clicking another tab).")]
    public bool pauseOnFocusLost = true;

    private RectTransform canvas;
    private Health playerHealth;
    private bool hadMouse;
    private float capturedFor;          // how long the mouse has stayed captured (unscaled seconds)
    private GameObject clickToPlay;     // "Click to play" prompt while the mouse isn't captured
    private Slider sensitivitySlider;
    private Text sensitivityValue;

    void Awake()
    {
        IsOpen = false;
        UIBuilder.EnsureEventSystem();
        Build();
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerHealth = p.GetComponent<Health>();
    }

    void OnDestroy()
    {
        if (IsOpen) Time.timeScale = 1f;
        IsOpen = false;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool togglePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);

        if (IsOpen)
        {
            clickToPlay.SetActive(false);
            if (togglePressed) Resume();
            return;
        }

        // Only pause during normal play: not while the Altar menu or game over has time stopped
        bool playing = Time.timeScale > 0f && (playerHealth == null || !playerHealth.IsDead);
        bool mouseCaptured = Cursor.lockState == CursorLockMode.Locked;
        clickToPlay.SetActive(playing && !mouseCaptured);
        if (!playing) { hadMouse = false; capturedFor = 0f; return; }

        // Browsers can grant the mouse and take it back a moment later (e.g. clicking again right after Esc),
        // so only count it as "lost" if it had been captured for a little while. Otherwise the
        // "Click to play" prompt shows and the next click grabs it.
        capturedFor = mouseCaptured ? capturedFor + Time.unscaledDeltaTime : 0f;
        if (mouseCaptured && capturedFor > 0.3f) hadMouse = true;
        bool lostMouse = pauseWhenMouseFreed && hadMouse && !mouseCaptured;
        if (!mouseCaptured) hadMouse = false;

        if (togglePressed || lostMouse) Pause();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && pauseOnFocusLost && !IsOpen && Time.timeScale > 0f && (playerHealth == null || !playerHealth.IsDead))
            Pause();
    }

    public void Pause()
    {
        IsOpen = true;
        hadMouse = false;
        capturedFor = 0f;
        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(PlayerMovement.SensitivitySetting);
        UpdateSensitivityText();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        canvas.gameObject.SetActive(true);
    }

    public void Resume()
    {
        canvas.gameObject.SetActive(false);
        Time.timeScale = 1f;
        IsOpen = false;
        PlayerPrefs.Save();
        // In a browser this only works from a click; otherwise the next click in the game captures the mouse
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        PlayerMovement.LastRecaptureFrame = Time.frameCount;   // the Resume click shouldn't also swing
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        IsOpen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void MainMenu()
    {
        Time.timeScale = 1f;
        IsOpen = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(mainMenuScene);
    }

    public void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void Build()
    {
        canvas = UIBuilder.MakeCanvas("Pause Menu", transform, 45);

        Image dim = UIBuilder.Panel("Dim", canvas, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.65f));
        UIBuilder.Stretch(dim.rectTransform);

        Image panel = UIBuilder.Panel("Panel", canvas, Vector2.zero, new Vector2(560, 720), UIBuilder.PanelColor);
        UIBuilder.SetBorder(panel, UIBuilder.Gold, 3f);
        Transform p = panel.transform;

        UIBuilder.Label("Title", p, "PAUSED", 56, UIBuilder.Gold, TextAnchor.MiddleCenter, new Vector2(0, 290), new Vector2(500, 70));

        bool canQuit = Application.platform != RuntimePlatform.WebGLPlayer;
        float y = 180f;
        UIBuilder.Button("Resume", p, "RESUME", 28, new Vector2(0, y), new Vector2(380, 70), Resume); y -= 90f;
        UIBuilder.Button("Restart", p, "RESTART", 28, new Vector2(0, y), new Vector2(380, 70), Restart); y -= 90f;
        UIBuilder.Button("Main Menu", p, "MAIN MENU", 28, new Vector2(0, y), new Vector2(380, 70), MainMenu); y -= 90f;
        if (canQuit) { UIBuilder.Button("Quit", p, "QUIT GAME", 28, new Vector2(0, y), new Vector2(380, 70), Quit); y -= 90f; }

        // Mouse sensitivity
        UIBuilder.Label("Sensitivity Label", p, "MOUSE SENSITIVITY", 20, UIBuilder.Gold, TextAnchor.MiddleLeft,
                        new Vector2(-40, -175), new Vector2(300, 30));
        sensitivityValue = UIBuilder.Label("Sensitivity Value", p, "", 20, UIBuilder.Marble, TextAnchor.MiddleRight,
                        new Vector2(140, -175), new Vector2(100, 30));
        sensitivitySlider = MakeSlider("Sensitivity Slider", p, new Vector2(0, -210), new Vector2(380, 26), 0.1f, 3f,
                        PlayerMovement.SensitivitySetting);
        sensitivitySlider.onValueChanged.AddListener(v => { PlayerMovement.SensitivitySetting = v; UpdateSensitivityText(); });
        UpdateSensitivityText();

        UIBuilder.Label("Controls", p,
            "WASD move · Mouse look · Click attack · Space jump · Shift roll\nR reload · E altar · Tab blessings · Esc pause",
            16, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0, -300), new Vector2(520, 50));

        canvas.gameObject.SetActive(false);

        // "Click to play" prompt (browsers only hand over the mouse after a click)
        RectTransform prompt = UIBuilder.MakeCanvas("Click To Play", transform, 44);
        Image bar = UIBuilder.Panel("Bar", prompt, new Vector2(0, -60), new Vector2(520, 70), new Color(0f, 0f, 0f, 0.6f));
        bar.raycastTarget = false;
        UIBuilder.Label("Text", bar.transform, "CLICK TO PLAY", 34, UIBuilder.Gold);
        clickToPlay = prompt.gameObject;
        clickToPlay.SetActive(false);
    }

    private void UpdateSensitivityText()
    {
        if (sensitivityValue != null) sensitivityValue.text = PlayerMovement.SensitivitySetting.ToString("0.0") + "x";
    }

    private static Slider MakeSlider(string name, Transform parent, Vector2 pos, Vector2 size, float min, float max, float value)
    {
        Image bg = UIBuilder.Panel(name, parent, pos, size, UIBuilder.CardColor);
        UIBuilder.SetBorder(bg, new Color(UIBuilder.Gold.r, UIBuilder.Gold.g, UIBuilder.Gold.b, 0.35f), 2f);

        RectTransform fillArea = UIBuilder.Rect("Fill Area", bg.transform, Vector2.zero, Vector2.zero);
        UIBuilder.Stretch(fillArea, 4f);
        Image fill = UIBuilder.Panel("Fill", fillArea, Vector2.zero, Vector2.zero, new Color(UIBuilder.Gold.r, UIBuilder.Gold.g, UIBuilder.Gold.b, 0.8f));
        fill.raycastTarget = false;
        UIBuilder.Stretch(fill.rectTransform);

        RectTransform handleArea = UIBuilder.Rect("Handle Slide Area", bg.transform, Vector2.zero, Vector2.zero);
        UIBuilder.Stretch(handleArea);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        Image handle = UIBuilder.Panel("Handle", handleArea, Vector2.zero, new Vector2(24f, 0f), UIBuilder.Marble);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(24f, 10f);

        Slider s = bg.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.SetValueWithoutNotify(value);
        return s;
    }
}
