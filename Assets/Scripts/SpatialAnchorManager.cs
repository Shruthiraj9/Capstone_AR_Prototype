using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class SpatialAnchorManager : MonoBehaviour
{
    public static SpatialAnchorManager Instance { get; private set; }

    [Header("Prefabs")]
    public GameObject poiAnchorPrefab;
    public GameObject subPOITealPrefab;
    public GameObject subPOIPurplePrefab;
    public GameObject subPOIAmberPrefab;
    public Transform  loadedAnchorsParent;

    private const string UuidCountKey  = "AnchorCount";
    private const string UuidKeyPrefix = "AnchorUUID_";
    private readonly List<OVRSpatialAnchor> _activeAnchors = new();
    public bool IsPlacing { get; private set; } = false;

    public enum PlacementMode { POI, SubPOI_Teal, SubPOI_Purple, SubPOI_Amber }
    public PlacementMode CurrentPlacementMode = PlacementMode.POI;

    private string _pendingName = "POI";
    private string _pendingBody = "";
    private string _pendingType = "POI";
    private bool   _triggerWasPressed = false;

    // Tracks the most recently placed POI so SubPOIs can be auto-parented
    private POIAnchor _lastPlacedPOI = null;

    // Fixed, known mapping of each SubPOI to its parent POI by name.
    // Parent links are rebuilt from this on load, so they no longer depend
    // on per-session UUID bookkeeping in PlayerPrefs.
    private static readonly Dictionary<string, string> SubToParentName = new()
    {
        { "Bar Handle",                    "Uncommon Press"  },
        { "Press Bed",                     "Uncommon Press"  },
        { "Ink Balls",                     "Uncommon Press"  },
        { "Counterweight Eagle",           "Columbian Press" },
        { "Compound Lever Arm",            "Columbian Press" },
        { "Columbian Press Bed",           "Columbian Press" },
        { "Early Relief Printing in Asia", "Display Case"    },
        { "Analog Type Manufacturing",     "Display Case"    },
        { "Letterform Design",             "Display Case"    },
    };

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    async void Start()
    {
        await Task.Delay(500);
        Debug.Log($"[SAM] Stored anchor count: {PlayerPrefs.GetInt("AnchorCount", 0)}");
        await LoadAllPersistedAnchorsAsync();
    }

    void Update()
    {
        OVRInput.FixedUpdate();

        float triggerValue = OVRInput.Get(
            OVRInput.Axis1D.PrimaryIndexTrigger,
            OVRInput.Controller.RTouch);

        if (triggerValue > 0.8f && !IsPlacing && !_triggerWasPressed)
        {
            _triggerWasPressed = true;
            PlaceAnchor();
        }
        if (triggerValue < 0.1f) _triggerWasPressed = false;

        if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch))
            UndoLastAnchor();
    }

    public void SetPendingContent(string name, string body, string type)
    {
        _pendingName = name;
        _pendingBody = body;
        _pendingType = type;
    }

    // Called by PlacementStatusDisplay to manually set which POI owns
    // the next SubPOIs being placed
    public void SetLastPlacedPOI(POIAnchor poi)
    {
        _lastPlacedPOI = poi;
    }

    private async void PlaceAnchor()
    {
        IsPlacing = true;

        Vector3    pos = OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch);
        Quaternion rot = OVRInput.GetLocalControllerRotation(OVRInput.Controller.RTouch);

        var ovrRig = FindObjectOfType<OVRCameraRig>();
        if (ovrRig != null)
        {
            pos = ovrRig.trackingSpace.TransformPoint(pos);
            rot = ovrRig.trackingSpace.rotation * rot;
        }
        else
        {
            var xrOrigin = FindObjectOfType<Unity.XR.CoreUtils.XROrigin>();
            if (xrOrigin != null)
            {
                pos = xrOrigin.transform.TransformPoint(pos);
                rot = xrOrigin.transform.rotation * rot;
            }
        }

        GameObject prefab = CurrentPlacementMode switch
        {
            PlacementMode.POI           => poiAnchorPrefab,
            PlacementMode.SubPOI_Teal   => subPOITealPrefab,
            PlacementMode.SubPOI_Purple => subPOIPurplePrefab,
            PlacementMode.SubPOI_Amber  => subPOIAmberPrefab,
            _                           => poiAnchorPrefab
        };

        if (prefab == null)
        {
            Debug.LogError($"[SAM] Prefab null for mode {CurrentPlacementMode}");
            IsPlacing = false;
            return;
        }

        GameObject anchorGO = Instantiate(prefab, pos, rot, loadedAnchorsParent);
        anchorGO.name = $"Anchor_{_pendingName}";

        var anchor = anchorGO.AddComponent<OVRSpatialAnchor>();

        float timeout = 10f, elapsed = 0f;
        while (!anchor.Created && elapsed < timeout)
        {
            await Task.Yield();
            elapsed += Time.deltaTime;
        }

        if (!anchor.Created)
        {
            Debug.LogError("[SAM] Anchor failed to create within timeout.");
            Destroy(anchorGO);
            IsPlacing = false;
            return;
        }

        ConfigureAnchorContent(anchorGO, _pendingName, _pendingBody);

        await SaveAnchorAsync(anchor);
        _activeAnchors.Add(anchor);
        PersistUUID(anchor.Uuid, _pendingName, _pendingBody, _pendingType);

        // Auto-assign parentPOI on SubPOIs at placement time (runtime convenience).
        // Parent links are also rebuilt by name on load, so this no longer needs
        // to persist anything.
        if (CurrentPlacementMode != PlacementMode.POI)
        {
            var sub = anchorGO.GetComponent<SubPOIAnchor>();
            if (sub != null && _lastPlacedPOI != null)
                sub.parentPOI = _lastPlacedPOI;
        }
        else
        {
            var poi = anchorGO.GetComponent<POIAnchor>();
            if (poi != null) _lastPlacedPOI = poi;
        }

        IsPlacing = false;

        if (UserContextManager.Instance != null)
            UserContextManager.Instance.RefreshAnchorCache();
    }

    private void ConfigureAnchorContent(GameObject anchorGO, string name, string body)
    {
        if (CurrentPlacementMode == PlacementMode.POI)
        {
            var poi = anchorGO.GetComponent<POIAnchor>();
            if (poi != null)
            {
                poi.poiName          = name;
                poi.introductionText = body;
                poi.RefreshContent();
            }
        }
        else
        {
            var sub = anchorGO.GetComponent<SubPOIAnchor>();
            if (sub != null)
            {
                sub.subPOIName = name;
                sub.detailText = body;
                sub.RefreshContent();
            }
        }
    }

    private async Task SaveAnchorAsync(OVRSpatialAnchor anchor)
    {
        var result = await anchor.SaveAnchorAsync();
        if (!result.Success)
            Debug.LogError($"[SAM] Save failed: {result.Status}");
    }

    private async Task LoadAllPersistedAnchorsAsync()
    {
        List<Guid> uuids = LoadPersistedUUIDs();
        if (uuids.Count == 0)
        {
            Debug.Log("[SAM] No persisted anchors found.");
            return;
        }

        var unboundAnchors = new List<OVRSpatialAnchor.UnboundAnchor>();
        var result = await OVRSpatialAnchor.LoadUnboundAnchorsAsync(uuids, unboundAnchors);
        if (!result.Success)
        {
            Debug.LogError("[SAM] LoadUnboundAnchorsAsync failed.");
            return;
        }

        // First pass — instantiate all anchors
        var loadedObjects = new Dictionary<Guid, GameObject>();

        foreach (var unbound in unboundAnchors)
        {
            bool localized = await unbound.LocalizeAsync();
            if (!localized)
            {
                Debug.LogWarning($"[SAM] Failed to localize {unbound.Uuid}");
                continue;
            }

            string savedName  = PlayerPrefs.GetString($"Name_{unbound.Uuid}", "");
            string savedBody  = PlayerPrefs.GetString($"Body_{unbound.Uuid}", "");
            string savedType  = PlayerPrefs.GetString($"Type_{unbound.Uuid}", "POI");
            string savedColor = PlayerPrefs.GetString($"Color_{unbound.Uuid}", "Teal");

            GameObject prefab = savedType == "POI" ? poiAnchorPrefab :
                savedColor == "Purple" ? subPOIPurplePrefab :
                savedColor == "Amber"  ? subPOIAmberPrefab  :
                subPOITealPrefab;

            if (savedType == "POI")
                CurrentPlacementMode = PlacementMode.POI;
            else if (savedColor == "Purple")
                CurrentPlacementMode = PlacementMode.SubPOI_Purple;
            else if (savedColor == "Amber")
                CurrentPlacementMode = PlacementMode.SubPOI_Amber;
            else
                CurrentPlacementMode = PlacementMode.SubPOI_Teal;

            GameObject anchorGO   = Instantiate(prefab, loadedAnchorsParent);
            var spatialAnchor     = anchorGO.AddComponent<OVRSpatialAnchor>();
            unbound.BindTo(spatialAnchor);
            anchorGO.name = $"Loaded_{savedName}";

            await Task.Yield();

            ConfigureAnchorContent(anchorGO, savedName, savedBody);

            if (savedType == "POI")
            {
                var poi = anchorGO.GetComponent<POIAnchor>();
                if (poi != null) poi.ForceShowLabel();
            }

            _activeAnchors.Add(spatialAnchor);
            loadedObjects[unbound.Uuid] = anchorGO;
            Debug.Log($"[SAM] Loaded: {savedName} ({savedType})");
        }

        // Second pass — link SubPOIs to their parent POI BY NAME.
        // This replaces the old UUID-based relink, which silently left SubPOIs
        // orphaned (and therefore invisible) whenever the stored ParentPOI_<uuid>
        // entry was missing or written in a different placement session.
        var loadedPOIs = new List<POIAnchor>();
        foreach (var go in loadedObjects.Values)
        {
            var poi = go.GetComponent<POIAnchor>();
            if (poi != null) loadedPOIs.Add(poi);
        }

        foreach (var go in loadedObjects.Values)
        {
            var sub = go.GetComponent<SubPOIAnchor>();
            if (sub == null) continue;

            if (!SubToParentName.TryGetValue(sub.subPOIName, out string parentName))
            {
                Debug.LogWarning($"[SAM] No parent mapping for SubPOI '{sub.subPOIName}'");
                continue;
            }

            var parent = loadedPOIs.Find(p => p.poiName == parentName);
            if (parent != null)
            {
                sub.parentPOI = parent;
                Debug.Log($"[SAM] Linked {sub.subPOIName} → {parent.poiName}");
            }
            else
            {
                Debug.LogWarning($"[SAM] Parent POI '{parentName}' not loaded for '{sub.subPOIName}'");
            }
        }

        CurrentPlacementMode = PlacementMode.POI;

        await Task.Yield();
        await Task.Yield();

        if (UserContextManager.Instance != null)
            UserContextManager.Instance.RefreshAnchorCache();

        Debug.Log($"[SAM] All anchors loaded. Total: {_activeAnchors.Count}");
    }

    public async void UndoLastAnchor()
    {
        if (_activeAnchors.Count == 0) return;

        var last = _activeAnchors[_activeAnchors.Count - 1];
        _activeAnchors.RemoveAt(_activeAnchors.Count - 1);

        int count = PlayerPrefs.GetInt(UuidCountKey, 0);
        if (count > 0)
        {
            PlayerPrefs.SetInt(UuidCountKey, count - 1);
            PlayerPrefs.Save();
        }

        var uuids = new HashSet<Guid> { last.Uuid };
        await OVRSpatialAnchor.EraseAnchorsAsync(anchors: null, uuids: uuids);
        Destroy(last.gameObject);

        if (UserContextManager.Instance != null)
            UserContextManager.Instance.RefreshAnchorCache();
    }

    public async void EraseAllAnchors()
    {
        var uuids = new HashSet<Guid>();
        foreach (var a in _activeAnchors) uuids.Add(a.Uuid);

        if (uuids.Count > 0)
        {
            var result = await OVRSpatialAnchor.EraseAnchorsAsync(anchors: null, uuids: uuids);
            if (!result.Success)
                Debug.LogError("[SAM] EraseAllAnchors failed.");
        }

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        foreach (var a in _activeAnchors)
            if (a != null) Destroy(a.gameObject);
        _activeAnchors.Clear();
        _lastPlacedPOI = null;

        if (UserContextManager.Instance != null)
            UserContextManager.Instance.RefreshAnchorCache();

        Debug.Log("[SAM] All anchors erased.");
    }

    private void PersistUUID(Guid uuid, string name, string body, string type)
    {
        string color = CurrentPlacementMode == PlacementMode.SubPOI_Purple ? "Purple" :
                       CurrentPlacementMode == PlacementMode.SubPOI_Amber  ? "Amber"  : "Teal";

        int count = PlayerPrefs.GetInt(UuidCountKey, 0);
        PlayerPrefs.SetString($"{UuidKeyPrefix}{count}", uuid.ToString());
        PlayerPrefs.SetString($"Name_{uuid}",  name);
        PlayerPrefs.SetString($"Body_{uuid}",  body);
        PlayerPrefs.SetString($"Type_{uuid}",  type);
        PlayerPrefs.SetString($"Color_{uuid}", color);
        PlayerPrefs.SetInt(UuidCountKey, count + 1);
        PlayerPrefs.Save();
    }

    private List<Guid> LoadPersistedUUIDs()
    {
        int count = PlayerPrefs.GetInt(UuidCountKey, 0);
        var list  = new List<Guid>();
        for (int i = 0; i < count; i++)
        {
            string raw = PlayerPrefs.GetString($"{UuidKeyPrefix}{i}", "");
            if (Guid.TryParse(raw, out Guid g)) list.Add(g);
        }
        return list;
    }
}