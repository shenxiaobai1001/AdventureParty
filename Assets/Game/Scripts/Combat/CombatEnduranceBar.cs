using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space fight endurance bar above the character. Hidden outside combat.
/// </summary>
[RequireComponent(typeof(CombatEndurance))]
public class CombatEnduranceBar : MonoBehaviour
{
    [SerializeField] Vector3 worldOffset = new Vector3(0f, 2.25f, 0f);
    [Tooltip("Rect size in canvas units; with worldScale 0.01 → ~1.2m × 0.14m.")]
    [SerializeField] Vector2 barSize = new Vector2(120f, 14f);
    [SerializeField] float worldScale = 0.01f;
    [SerializeField] Color fillColor = new Color(0.35f, 0.75f, 0.95f, 0.95f);
    [SerializeField] Color backColor = new Color(0.05f, 0.07f, 0.09f, 0.85f);
    [SerializeField] Color lowColor = new Color(0.95f, 0.45f, 0.2f, 0.95f);

    CombatEndurance _endurance;
    Canvas _canvas;
    RectTransform _canvasRt;
    Image _fill;
    Image _back;
    Transform _cameraTransform;
    Sprite _whiteSprite;

    void Awake()
    {
        _endurance = GetComponent<CombatEndurance>();
        BuildUi();
        _endurance.Changed += OnEnduranceChanged;
        Refresh();
    }

    void OnDestroy()
    {
        if (_endurance)
            _endurance.Changed -= OnEnduranceChanged;
        if (_whiteSprite)
            Destroy(_whiteSprite);
    }

    void LateUpdate()
    {
        if (!_canvas)
            return;

        if (!_cameraTransform)
        {
            var cam = Camera.main;
            if (cam)
            {
                _cameraTransform = cam.transform;
                _canvas.worldCamera = cam;
            }
        }

        _canvas.transform.position = transform.position + worldOffset;
        if (_cameraTransform)
        {
            _canvas.transform.rotation = Quaternion.LookRotation(
                _canvas.transform.position - _cameraTransform.position,
                Vector3.up);
        }

        // Keep world size stable even if the character root is scaled.
        var lossy = transform.lossyScale;
        _canvas.transform.localScale = new Vector3(
            worldScale / Mathf.Max(0.001f, lossy.x),
            worldScale / Mathf.Max(0.001f, lossy.y),
            worldScale / Mathf.Max(0.001f, lossy.z));

        var show = _endurance && _endurance.ShouldShowBar;
        if (_canvas.gameObject.activeSelf != show)
            _canvas.gameObject.SetActive(show);
    }

    void OnEnduranceChanged(CombatEndurance _)
    {
        Refresh();
    }

    void Refresh()
    {
        if (!_endurance || !_fill)
            return;

        _fill.fillAmount = Mathf.Clamp01(_endurance.Ratio);
        _fill.color = _endurance.IsLow ? lowColor : fillColor;
    }

    void BuildUi()
    {
        var existing = transform.Find("CombatEnduranceBarCanvas");
        if (existing)
        {
            Destroy(existing.gameObject);
        }

        _whiteSprite = CreateWhiteSprite();

        var canvasGo = new GameObject("CombatEnduranceBarCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 80;
        if (Camera.main)
            _canvas.worldCamera = Camera.main;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 100f;
        scaler.referencePixelsPerUnit = 100f;

        _canvasRt = _canvas.GetComponent<RectTransform>();
        _canvasRt.sizeDelta = barSize;
        _canvasRt.localScale = Vector3.one * worldScale;

        var backGo = new GameObject("Back", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backGo.transform.SetParent(canvasGo.transform, false);
        var backRt = backGo.GetComponent<RectTransform>();
        backRt.anchorMin = Vector2.zero;
        backRt.anchorMax = Vector2.one;
        backRt.offsetMin = Vector2.zero;
        backRt.offsetMax = Vector2.zero;
        _back = backGo.GetComponent<Image>();
        _back.sprite = _whiteSprite;
        _back.color = backColor;
        _back.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillGo.transform.SetParent(backGo.transform, false);
        var fillRt = fillGo.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(2f, 2f);
        fillRt.offsetMax = new Vector2(-2f, -2f);
        _fill = fillGo.GetComponent<Image>();
        _fill.sprite = _whiteSprite;
        _fill.color = fillColor;
        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Horizontal;
        _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        _fill.raycastTarget = false;

        canvasGo.SetActive(false);
    }

    static Sprite CreateWhiteSprite()
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var pixels = new Color[16];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        tex.name = "CombatEnduranceBarWhite";
        return Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
    }
}
