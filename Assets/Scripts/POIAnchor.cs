using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class POIAnchor : MonoBehaviour
{
    public enum POIState { Label, LabelGazed, Modal }

    [Header("References")]
    public GameObject labelObject;
    public GameObject modalObject;
    public GameObject hintObject;
    public TextMeshProUGUI labelText;
    public TextMeshProUGUI modalTitleText;
    public TextMeshProUGUI modalBodyText;
    public TextMeshProUGUI hintText;
    public Image labelBackground;

    [Header("Content")]
    public string poiName;
    [TextArea] public string introductionText;

    [Header("Settings")]
    public float proximityRadius = 1.2f;
    public float fadeSpeed = 3f;
    public float gazeAngleThreshold = 12f;
    public float hintDelay = 1.5f;
    public float subPOIRevealDelay = 2.5f;
    public float subPOIRevealGap = 0.4f;

    [Header("Colors")]
    public Color labelDefaultColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);
    public Color labelGazedColor   = new Color(0.12f, 0.39f, 0.86f, 0.90f);

    public POIState CurrentState { get; private set; } = POIState.Label;

    private CanvasGroup _labelCanvasGroup;
    private CanvasGroup _modalCanvasGroup;
    private CanvasGroup _hintCanvasGroup;
    private float   _labelTargetAlpha  = 1f;
    private float   _modalTargetAlpha  = 0f;
    private float   _hintTargetAlpha   = 0f;
    private Vector3 _modalTargetScale  = Vector3.zero;
    private Transform _cam;
    private bool _sequenceStarted = false;
    private Coroutine _revealCoroutine;

    void Start()
    {
        _cam = Camera.main?.transform;

        _labelCanvasGroup = GetOrAddCanvasGroup(labelObject);
        _modalCanvasGroup = GetOrAddCanvasGroup(modalObject);

        if (hintObject)
        {
            hintObject.SetActive(false);
            _hintCanvasGroup = GetOrAddCanvasGroup(hintObject);
            if (_hintCanvasGroup) _hintCanvasGroup.alpha = 0f;
        }

        if (labelText)      labelText.text     = poiName;
        if (modalTitleText) modalTitleText.text = poiName;
        if (modalBodyText)  modalBodyText.text  = introductionText;
        if (hintText)       hintText.text       = "Dwell on parts of the artifact to learn more";

        if (labelBackground) labelBackground.color = labelDefaultColor;

        if (modalObject)
        {
            modalObject.transform.localPosition = Vector3.zero;
            modalObject.transform.localScale    = Vector3.zero;
        }

        if (_labelCanvasGroup)
        {
            _labelCanvasGroup.alpha = 1f;
            _labelTargetAlpha = 1f;
        }
        if (_modalCanvasGroup) _modalCanvasGroup.alpha = 0f;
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

        if (_modalCanvasGroup)
            _modalCanvasGroup.alpha = Mathf.Lerp(
                _modalCanvasGroup.alpha, _modalTargetAlpha,
                Time.deltaTime * fadeSpeed);

        if (modalObject)
            modalObject.transform.localScale = Vector3.Lerp(
                modalObject.transform.localScale, _modalTargetScale,
                Time.deltaTime * fadeSpeed * 1.5f);

        if (_hintCanvasGroup != null)
            _hintCanvasGroup.alpha = Mathf.Lerp(
                _hintCanvasGroup.alpha, _hintTargetAlpha,
                Time.deltaTime * fadeSpeed);

        // Gaze coloring while label is showing
        if (CurrentState == POIState.Label || CurrentState == POIState.LabelGazed)
        {
            bool gazed = IsInGaze();
            if (gazed && CurrentState == POIState.Label)
                SetLabelGazed(true);
            else if (!gazed && CurrentState == POIState.LabelGazed)
                SetLabelGazed(false);
        }
    }

    public void SetState(POIState newState)
    {
        CurrentState = newState;

        switch (newState)
        {
            case POIState.Label:
                _labelTargetAlpha = 1f;
                _modalTargetAlpha = 0f;
                _modalTargetScale = Vector3.zero;
                _hintTargetAlpha  = 0f;
                if (hintObject)
                {
                    hintObject.SetActive(false);
                    if (_hintCanvasGroup != null) _hintCanvasGroup.alpha = 0f;
                }
                if (labelBackground) labelBackground.color = labelDefaultColor;
                _sequenceStarted = false;
                if (_revealCoroutine != null)
                {
                    StopCoroutine(_revealCoroutine);
                    _revealCoroutine = null;
                }
                HideMySubPOIs();
                break;

            case POIState.LabelGazed:
                _labelTargetAlpha = 1f;
                _modalTargetAlpha = 0f;
                _modalTargetScale = Vector3.zero;
                _hintTargetAlpha  = 0f;
                if (hintObject)
                {
                    hintObject.SetActive(false);
                    if (_hintCanvasGroup != null) _hintCanvasGroup.alpha = 0f;
                }
                if (labelBackground) labelBackground.color = labelGazedColor;
                _sequenceStarted = false;
                if (_revealCoroutine != null)
                {
                    StopCoroutine(_revealCoroutine);
                    _revealCoroutine = null;
                }
                HideMySubPOIs();
                break;

            case POIState.Modal:
                _labelTargetAlpha = 0f;
                _modalTargetAlpha = 1f;
                _modalTargetScale = Vector3.one;
                if (labelBackground) labelBackground.color = labelGazedColor;
                if (!_sequenceStarted)
                {
                    _sequenceStarted = true;
                    _revealCoroutine = StartCoroutine(RevealSequence());
                }
                break;
        }
    }

    private IEnumerator RevealSequence()
    {
        yield return new WaitForSeconds(hintDelay);
        if (CurrentState != POIState.Modal) yield break;

        if (hintObject)
        {
            hintObject.SetActive(true);
            _hintTargetAlpha = 1f;
        }

        yield return new WaitForSeconds(subPOIRevealDelay - hintDelay);
        if (CurrentState != POIState.Modal) yield break;

        // Only reveal SubPOIs that belong to this POI
        List<SubPOIAnchor> mySubPOIs = GetMySubPOIs();
        foreach (var sub in mySubPOIs)
        {
            if (CurrentState != POIState.Modal) yield break;
            sub.EnableGaze(true);
            sub.ShowLabel(true);
            yield return new WaitForSeconds(subPOIRevealGap);
        }
    }

    // Only hides SubPOIs parented to this POI
    private void HideMySubPOIs()
    {
        List<SubPOIAnchor> mySubPOIs = GetMySubPOIs();
        foreach (var sub in mySubPOIs)
        {
            sub.EnableGaze(false);
            sub.ForceHide();
        }
    }

    // Returns all SubPOIAnchors in the scene that belong to this POI
    private List<SubPOIAnchor> GetMySubPOIs()
    {
        var result = new List<SubPOIAnchor>();
        SubPOIAnchor[] allSubs = FindObjectsOfType<SubPOIAnchor>();
        foreach (var sub in allSubs)
        {
            if (sub.parentPOI == this)
                result.Add(sub);
        }
        return result;
    }

    private void SetLabelGazed(bool gazed)
    {
        if (gazed)
        {
            CurrentState = POIState.LabelGazed;
            if (labelBackground) labelBackground.color = labelGazedColor;
        }
        else
        {
            CurrentState = POIState.Label;
            if (labelBackground) labelBackground.color = labelDefaultColor;
        }
    }

    private bool IsInGaze()
    {
        if (_cam == null) return false;
        Vector3 dirToThis = (transform.position - _cam.position).normalized;
        float angle = Vector3.Angle(_cam.forward, dirToThis);
        return angle <= gazeAngleThreshold;
    }

    public float GetProximityRadius() => proximityRadius;

    public void ForceShowLabel()
    {
        CurrentState = POIState.Label;
        if (_labelCanvasGroup != null)
        {
            _labelCanvasGroup.alpha = 1f;
            _labelTargetAlpha = 1f;
        }
        if (_modalCanvasGroup != null)
        {
            _modalCanvasGroup.alpha = 0f;
            _modalTargetAlpha = 0f;
        }
        if (modalObject != null)
            modalObject.transform.localScale = Vector3.zero;
        _modalTargetScale = Vector3.zero;
        _sequenceStarted  = false;
        if (labelBackground) labelBackground.color = labelDefaultColor;
    }

    public void RefreshContent()
    {
        if (labelText)      labelText.text     = poiName;
        if (modalTitleText) modalTitleText.text = poiName;
        if (modalBodyText)  modalBodyText.text  = introductionText;
        if (_labelCanvasGroup)
        {
            _labelCanvasGroup.alpha = 1f;
            _labelTargetAlpha = 1f;
        }
    }

    private CanvasGroup GetOrAddCanvasGroup(GameObject go)
    {
        if (go == null) return null;
        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null) cg = go.AddComponent<CanvasGroup>();
        return cg;
    }
}