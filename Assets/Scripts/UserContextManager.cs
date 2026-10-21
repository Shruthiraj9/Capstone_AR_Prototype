using UnityEngine;

public class UserContextManager : MonoBehaviour
{
    public static UserContextManager Instance { get; private set; }

    [Header("Mode")]
    public bool isAdaptiveMode = true;

    private Transform _cam;

    private POIAnchor[]    _allPOIs;
    private SubPOIAnchor[] _allSubPOIs;

    private bool  _cacheReady      = false;
    private float _cacheRetryTimer = 0f;
    private const float CacheRetryInterval = 1f;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        _cam = Camera.main?.transform;
        RefreshAnchorCache();
    }

    public void RefreshAnchorCache()
    {
        _allPOIs    = FindObjectsOfType<POIAnchor>();
        _allSubPOIs = FindObjectsOfType<SubPOIAnchor>();

        // Mark ready only when we actually find something
        if (_allPOIs != null && _allPOIs.Length > 0)
        {
            _cacheReady = true;
            Debug.Log($"[UCM] Cache ready — {_allPOIs.Length} POIs, {_allSubPOIs.Length} SubPOIs");
        }
        else
        {
            _cacheReady = false;
        }
    }

    void Update()
    {
        if (_cam == null) return;

        // Fallback retry until anchors are loaded and found
        if (!_cacheReady)
        {
            _cacheRetryTimer += Time.deltaTime;
            if (_cacheRetryTimer >= CacheRetryInterval)
            {
                _cacheRetryTimer = 0f;
                RefreshAnchorCache();
                Debug.Log($"[UCM] Cache retry — POIs found: {_allPOIs?.Length ?? 0}");
            }
            return;
        }

        if (!isAdaptiveMode)
        {
            // Static mode — everything fully visible, all the time.
            foreach (var poi in _allPOIs)
            {
                if (poi == null) continue;
                poi.SetState(POIAnchor.POIState.Modal);
            }
            foreach (var sub in _allSubPOIs)
            {
                if (sub == null) continue;
                // Order matters: disable gaze FIRST so the gaze-driven
                // "collapse when the user looks away" logic in SubPOIAnchor
                // can never fire in static mode. Calling EnableGaze(false)
                // while a detail is already visible would hide it, so it must
                // come before ShowDetail(true), not after.
                sub.EnableGaze(false);
                sub.ShowLabel(true);
                sub.ShowDetail(true);
            }
            return;
        }

        // Adaptive mode
        bool anyPOIInProximity = false;

        foreach (var poi in _allPOIs)
        {
            if (poi == null) continue;

            float dist       = Vector3.Distance(_cam.position, poi.transform.position);
            bool  inProximity = dist <= poi.GetProximityRadius();

            if (inProximity)
            {
                anyPOIInProximity = true;
                if (poi.CurrentState != POIAnchor.POIState.Modal)
                    poi.SetState(POIAnchor.POIState.Modal);
            }
            else
            {
                bool gazed = IsInGaze(poi.transform.position, 25f);
                if (poi.CurrentState == POIAnchor.POIState.Modal)
                {
                    poi.SetState(gazed
                        ? POIAnchor.POIState.LabelGazed
                        : POIAnchor.POIState.Label);
                }
            }
        }

        if (!anyPOIInProximity)
        {
            foreach (var sub in _allSubPOIs)
            {
                if (sub != null) sub.ForceHide();
            }
        }
    }

    private bool IsInGaze(Vector3 targetPos, float angleThreshold)
    {
        if (_cam == null) return false;
        Vector3 dir   = (targetPos - _cam.position).normalized;
        float   angle = Vector3.Angle(_cam.forward, dir);
        return angle <= angleThreshold;
    }

    public void SetAdaptiveMode(bool adaptive)
    {
        isAdaptiveMode = adaptive;
        Debug.Log($"[UCM] Mode set to: {(adaptive ? "Adaptive" : "Static")}");
    }
}