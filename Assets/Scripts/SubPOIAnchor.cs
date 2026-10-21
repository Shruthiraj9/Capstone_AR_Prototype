using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class SubPOIAnchor : MonoBehaviour
{
    [Header("Parent POI")]
    public POIAnchor parentPOI;

    [Header("Label References")]
    public GameObject labelCanvas;
    public TextMeshProUGUI labelText;
    public Image labelBackground;

    [Header("Detail References")]
    public GameObject detailModalObject;
    public TextMeshProUGUI detailTitleText;
    public TextMeshProUGUI detailBodyText;
    public Image detailBGImage;
    public Image detailAccentBar;

    [Header("Arrow")]
    public GameObject arrowObject;

    [Header("Content")]
    public string subPOIName;
    [TextArea] public string detailText;

    [Header("Settings")]
    public float dwellThreshold     = 0.8f;
    public float gazeAngleThreshold = 15f;
    public float fadeSpeed          = 4f;
    public bool  gazeEnabled        = false;

    [Header("Colors")]
    public Color bgColor      = new Color(0.04f, 0.24f, 0.27f, 0.94f);
    public Color accentColor  = new Color(0.08f, 0.71f, 0.78f, 1f);
    public Color labelBGColor = new Color(0.08f, 0.71f, 0.78f, 0.86f);

    public bool IsDetailVisible { get; private set; } = false;
    public bool IsLabelVisible  { get; private set; } = false;

    private float _dwellTimer = 0f;
    private CanvasGroup _labelCanvasGroup;
    private CanvasGroup _detailCanvasGroup;
    private float   _labelTargetAlpha  = 0f;
    private float   _detailTargetAlpha = 0f;
    private Vector3 _detailTargetScale = Vector3.zero;
    private Transform _cam;
    private bool _hideArrowPermanently = false;

    void Start()
    {
        _cam = Camera.main?.transform;

        _labelCanvasGroup  = GetOrAddCanvasGroup(labelCanvas);
        _detailCanvasGroup = GetOrAddCanvasGroup(detailModalObject);

        if (arrowObject != null) arrowObject.SetActive(false);

        if (labelText)       labelText.text      = subPOIName;
        if (detailTitleText) detailTitleText.text = subPOIName;
        if (detailBodyText)  detailBodyText.text  = detailText;

        if (detailBGImage)   detailBGImage.color   = bgColor;
        if (detailAccentBar) detailAccentBar.color  = accentColor;
        if (labelBackground) labelBackground.color  = labelBGColor;

        if (labelText != null)
        {
            labelText.enableWordWrapping = false;
            labelText.enableAutoSizing   = true;
            labelText.fontSizeMin        = 6f;
            labelText.fontSizeMax        = labelText.fontSize > 0 ? labelText.fontSize : 24f;
        }

        if (detailModalObject)
            detailModalObject.transform.localScale = Vector3.zero;

        if (_labelCanvasGroup)  _labelCanvasGroup.alpha  = 0f;
        if (_detailCanvasGroup) _detailCanvasGroup.alpha = 0f;

        _labelTargetAlpha  = 0f;
        _detailTargetAlpha = 0f;

        SetArrowOrientation();
    }

    void Update()
    {
        if (_cam == null) return;

        // Billboard
        Vector3 dir = _cam.position - transform.position;
        dir.y = 0;
        if (dir != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(-dir);

        // Smooth fades
        if (_labelCanvasGroup)
            _labelCanvasGroup.alpha = Mathf.Lerp(
                _labelCanvasGroup.alpha, _labelTargetAlpha,
                Time.deltaTime * fadeSpeed);

        if (_detailCanvasGroup)
            _detailCanvasGroup.alpha = Mathf.Lerp(
                _detailCanvasGroup.alpha, _detailTargetAlpha,
                Time.deltaTime * fadeSpeed);

        if (detailModalObject)
            detailModalObject.transform.localScale = Vector3.Lerp(
                detailModalObject.transform.localScale, _detailTargetScale,
                Time.deltaTime * fadeSpeed * 1.5f);

        // Gaze + dwell
        if (gazeEnabled && IsLabelVisible && !IsDetailVisible)
        {
            bool isGazed = IsInGaze();
            if (isGazed)
            {
                _dwellTimer += Time.deltaTime;
                if (_dwellTimer >= dwellThreshold)
                    ShowDetail(true);
            }
            else
            {
                _dwellTimer = 0f;
            }
        }

        // Collapse detail when user looks away
        if (gazeEnabled && IsDetailVisible && !IsInGaze())
            ShowDetail(false);
    }

    private void SetArrowOrientation()
    {
        if (arrowObject == null) return;

        switch (subPOIName)
        {
            // Display Case — no arrow
            case "Early Relief Printing in Asia":
            case "Analog Type Manufacturing":
            case "Letterform Design":
                arrowObject.SetActive(false);
                _hideArrowPermanently = true;
                break;

            // Uncommon Press
            case "Bar Handle":
            case "Press Bed":
                // Negative Y — rotate down
                arrowObject.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                break;

            case "Ink Balls":
                // Default positive X — no change
                break;

            // Columbian Press
            case "Counterweight Eagle":
                // Negative X — flip 180 on Y
                arrowObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                break;

            case "Compound Lever Arm":
            case "Columbian Press Bed":
                // Negative Y — rotate down
                arrowObject.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                break;
        }
    }

    private bool IsInGaze()
    {
        if (_cam == null) return false;
        Vector3 dirToThis = (transform.position - _cam.position).normalized;
        float angle = Vector3.Angle(_cam.forward, dirToThis);
        return angle <= gazeAngleThreshold;
    }

    public void ShowLabel(bool show)
    {
        IsLabelVisible    = show;
        _labelTargetAlpha = show ? 1f : 0f;
        if (!show)
        {
            _dwellTimer = 0f;
            if (IsDetailVisible) ShowDetail(false);
        }
    }

    public void ShowDetail(bool show)
    {
        IsDetailVisible    = show;
        _detailTargetAlpha = show ? 1f : 0f;
        _detailTargetScale = show ? Vector3.one : Vector3.zero;
        _labelTargetAlpha  = show ? 0f : (IsLabelVisible ? 1f : 0f);

        if (arrowObject != null && !_hideArrowPermanently)
            arrowObject.SetActive(show);
    }

    public void ForceShowDetail()
    {
        IsLabelVisible     = true;
        IsDetailVisible    = true;
        _labelTargetAlpha  = 0f;
        _detailTargetAlpha = 1f;
        _detailTargetScale = Vector3.one;

        if (arrowObject != null && !_hideArrowPermanently)
            arrowObject.SetActive(true);
    }

    public void ForceHide()
    {
        _dwellTimer        = 0f;
        IsLabelVisible     = false;
        IsDetailVisible    = false;
        _labelTargetAlpha  = 0f;
        _detailTargetAlpha = 0f;
        _detailTargetScale = Vector3.zero;

        if (arrowObject != null && !_hideArrowPermanently)
            arrowObject.SetActive(false);
    }

    public void EnableGaze(bool enable)
    {
        gazeEnabled = enable;
        if (!enable)
        {
            _dwellTimer = 0f;
            if (IsDetailVisible) ShowDetail(false);
        }
    }

    public void RefreshContent()
    {
        if (labelText)       labelText.text      = subPOIName;
        if (detailTitleText) detailTitleText.text = subPOIName;
        if (detailBodyText)  detailBodyText.text  = detailText;
    }

    private CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        if (go == null) return null;
        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null) cg = go.AddComponent<CanvasGroup>();
        return cg;
    }
}