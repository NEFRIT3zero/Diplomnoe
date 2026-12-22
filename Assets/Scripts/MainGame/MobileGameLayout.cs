using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Arranges the existing SampleScene controls for a portrait mobile layout.
/// Attach this component to the scene Canvas.
/// </summary>
[DisallowMultipleComponent]
public class MobileGameLayout : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private Camera sceneCamera;
    [Range(0.35f, 0.7f)]
    [SerializeField] private float sceneHeight = 0.53f;

    [Header("Existing UI (auto-found by name when empty)")]
    [SerializeField] private TMP_InputField codeInput;
    [SerializeField] private TMP_Text outputText;
    [SerializeField] private Button runButton;

    [Header("Editor layout")]
    [Range(0.2f, 0.4f)]
    [SerializeField] private float editorHeight = 0.31f;
    [Range(0.04f, 0.12f)]
    [SerializeField] private float runButtonHeight = 0.065f;

    private RectTransform canvasRect;
    private Image editorBackground;
    private Vector2 previousPointerPosition;
    private int activeFingerId = -1;
    private bool isDragging;

    private void Awake()
    {
        Screen.orientation = ScreenOrientation.Portrait;
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = false;
        Screen.autorotateToLandscapeRight = false;

        canvasRect = GetComponent<RectTransform>();
        if (sceneCamera == null)
            sceneCamera = Camera.main;

        FindControls();
        ConfigureCanvas();
        CreateEditorBackground();
        ApplyLayout();
    }

    private void OnEnable()
    {
        ApplyCameraViewport();
    }

    private void FindControls()
    {
        if (codeInput == null)
        {
            Transform inputTransform = transform.Find("CodeInput");
            if (inputTransform != null)
                codeInput = inputTransform.GetComponent<TMP_InputField>();
        }

        if (outputText == null)
        {
            Transform outputTransform = transform.Find("OutputText");
            if (outputTransform != null)
                outputText = outputTransform.GetComponent<TMP_Text>();
        }

        if (runButton == null)
        {
            Transform buttonTransform = transform.Find("RunButton");
            if (buttonTransform != null)
                runButton = buttonTransform.GetComponent<Button>();
        }

        if (codeInput == null)
            Debug.LogError("MobileGameLayout: не найден TMP_InputField с именем CodeInput.", this);
        if (outputText == null)
            Debug.LogWarning("MobileGameLayout: не найден TMP_Text с именем OutputText.", this);
        if (runButton == null)
            Debug.LogError("MobileGameLayout: не найдена Button с именем RunButton.", this);
    }

    private void ConfigureCanvas()
    {
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }
    }

    private void CreateEditorBackground()
    {
        Transform existing = transform.Find("MobileEditorBackground");
        if (existing != null)
        {
            editorBackground = existing.GetComponent<Image>();
            return;
        }

        GameObject backgroundObject = new GameObject(
            "MobileEditorBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        backgroundObject.transform.SetParent(transform, false);
        backgroundObject.transform.SetAsFirstSibling();

        RectTransform rect = backgroundObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(1f, sceneHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        editorBackground = backgroundObject.GetComponent<Image>();
        editorBackground.color = new Color(0.075f, 0.09f, 0.12f, 1f);
        editorBackground.raycastTarget = false;
    }

    private void ApplyLayout()
    {
        float sceneTop = sceneHeight;
        float outputHeight = 0.065f;
        float buttonTop = 0.085f;
        float inputBottom = buttonTop + runButtonHeight + 0.025f;
        float inputTop = Mathf.Max(inputBottom + 0.12f, editorHeight + 0.02f);

        if (codeInput != null)
        {
            RectTransform rect = codeInput.GetComponent<RectTransform>();
            SetAnchors(rect, new Vector2(0.035f, inputBottom),
                new Vector2(0.965f, Mathf.Min(0.39f, inputTop)));
            codeInput.lineType = TMP_InputField.LineType.MultiLineNewline;
            codeInput.contentType = TMP_InputField.ContentType.Standard;
            codeInput.shouldHideMobileInput = false;
            codeInput.textComponent.enableWordWrapping = false;
            codeInput.textComponent.fontSize = 30f;
            codeInput.textComponent.color = new Color(0.88f, 0.91f, 0.96f);
            codeInput.targetGraphic.color = new Color(0.11f, 0.13f, 0.17f, 1f);
        }

        if (runButton != null)
        {
            RectTransform rect = runButton.GetComponent<RectTransform>();
            SetAnchors(rect, new Vector2(0.035f, 0.02f),
                new Vector2(0.965f, buttonTop));
        }

        if (outputText != null)
        {
            RectTransform rect = outputText.GetComponent<RectTransform>();
            SetAnchors(rect, new Vector2(0.045f, sceneTop - outputHeight),
                new Vector2(0.955f, sceneTop - 0.005f));
            outputText.fontSize = 22f;
            outputText.color = new Color(0.82f, 0.87f, 0.94f);
            outputText.alignment = TextAlignmentOptions.MidlineLeft;
            outputText.enableWordWrapping = true;
        }

        if (editorBackground != null)
        {
            editorBackground.color = new Color(0.075f, 0.09f, 0.12f, 1f);
        }

        ApplyCameraViewport();
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        if (rect == null)
            return;

        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private void ApplyCameraViewport()
    {
        if (sceneCamera != null)
            sceneCamera.rect = new Rect(0f, sceneHeight, 1f, 1f - sceneHeight);
    }

    private void Update()
    {
        HandleTouchPan();
#if UNITY_EDITOR
        HandleMousePan();
#endif
    }

    private void HandleTouchPan()
    {
        if (Input.touchCount == 0)
        {
            activeFingerId = -1;
            isDragging = false;
            return;
        }

        Touch touch = Input.GetTouch(0);

        if (touch.phase == TouchPhase.Began)
        {
            if (IsOverEditor(touch.position))
                return;

            activeFingerId = touch.fingerId;
            previousPointerPosition = touch.position;
            isDragging = true;
            return;
        }

        if (!isDragging || touch.fingerId != activeFingerId)
            return;

        if (touch.phase == TouchPhase.Moved)
        {
            PanCamera(touch.position - previousPointerPosition);
            previousPointerPosition = touch.position;
        }
        else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
        {
            isDragging = false;
            activeFingerId = -1;
        }
    }

#if UNITY_EDITOR
    private void HandleMousePan()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (IsOverEditor(Input.mousePosition))
                return;

            previousPointerPosition = Input.mousePosition;
            isDragging = true;
        }
        else if (Input.GetMouseButton(0) && isDragging)
        {
            Vector2 current = Input.mousePosition;
            PanCamera(current - previousPointerPosition);
            previousPointerPosition = current;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
        }
    }
#endif

    private bool IsOverEditor(Vector2 screenPosition)
    {
        if (screenPosition.y / Screen.height >= sceneHeight)
            return false;

        if (EventSystem.current == null)
            return true;

#if UNITY_EDITOR || UNITY_STANDALONE
        return EventSystem.current.IsPointerOverGameObject();
#else
        return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
#endif
    }

    private void PanCamera(Vector2 screenDelta)
    {
        if (sceneCamera == null || !sceneCamera.orthographic)
            return;

        float worldUnitsPerPixel = (sceneCamera.orthographicSize * 2f) /
                                   Mathf.Max(1f, sceneCamera.pixelHeight);
        Vector3 movement = new Vector3(
            -screenDelta.x * worldUnitsPerPixel,
            -screenDelta.y * worldUnitsPerPixel,
            0f);

        sceneCamera.transform.position += movement;
    }
}
