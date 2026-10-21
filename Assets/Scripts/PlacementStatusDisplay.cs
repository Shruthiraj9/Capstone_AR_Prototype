using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.XR;

public class PlacementStatusDisplay : MonoBehaviour
{
    [Header("References")]
    public TextMeshPro statusText;

    [Header("Setup Mode")]
    public bool setupMode = true;

    [Header("Erase On Start")]
    public bool eraseAllOnStart = false;

    private readonly string[] _names = {
        // POIs
        "Uncommon Press",
        "Columbian Press",
        "Display Case",
        // Uncommon Press SubPOIs
        "Bar Handle",
        "Press Bed",
        "Ink Balls",
        // Columbian Press SubPOIs
        "Counterweight Eagle",
        "Compound Lever Arm",
        "Columbian Press Bed",
        // Display Case SubPOIs
        "Early Relief Printing in Asia",
        "Analog Type Manufacturing",
        "Letterform Design"
    };

    private readonly string[] _bodies = {
        // POIs
        "A reconstruction of an English wooden common press, circa 1770. Built in 2016 by five RIT students as a senior capstone project.",
        "An ornate cast iron hand press made in London by J.M. Powell in 1874. Uses compounding levers to print an entire broadsheet in one pull.",
        "An exhibit tracing the history of type from early relief printing in Asia through analog manufacturing to modern digital letterform design.",
        // Uncommon Press SubPOIs
        "The long lever the printer pulls to drive the platen down and transfer ink from type to paper in a single motion.",
        "The flat sliding surface where the inked type form is placed before being rolled under the platen for printing.",
        "The two round hand-held pads used to ink the type by hand before each impression.",
        // Columbian Press SubPOIs
        "The large cast iron American eagle at the top acts as a mechanical counterweight helping lift the platen back up after each impression.",
        "The system of connected levers that multiplies the pulling force enough to press the entire type form in one motion.",
        "The flat surface that slides out to receive paper then rolls back under the platen for the impression.",
        // Display Case SubPOIs
        "Relief printing dates to ancient Asia. This section shows a woodblock for a Feng Shui manual printed in Edo Japan circa 1798, and bronze Korean printing type from around 1400.",
        "Letterpress printing arrived in Europe with Gutenberg's lead alloy type. This section traces analog type manufacturing from hand-cast individual sorts through mechanized typesetting.",
        "Typeface designs for the Latin alphabet evolved over five centuries. Classifications shown include Blackletter from 1440, Serif from 1465, Script from 1557, and Sans Serif from 1816."
    };

    private readonly string[] _types = {
        "POI", "POI", "POI",
        "SubPOI", "SubPOI", "SubPOI",
        "SubPOI", "SubPOI", "SubPOI",
        "SubPOI", "SubPOI", "SubPOI"
    };

    private readonly SpatialAnchorManager.PlacementMode[] _modes = {
        SpatialAnchorManager.PlacementMode.POI,
        SpatialAnchorManager.PlacementMode.POI,
        SpatialAnchorManager.PlacementMode.POI,
        SpatialAnchorManager.PlacementMode.SubPOI_Teal,
        SpatialAnchorManager.PlacementMode.SubPOI_Purple,
        SpatialAnchorManager.PlacementMode.SubPOI_Amber,
        SpatialAnchorManager.PlacementMode.SubPOI_Teal,
        SpatialAnchorManager.PlacementMode.SubPOI_Purple,
        SpatialAnchorManager.PlacementMode.SubPOI_Amber,
        SpatialAnchorManager.PlacementMode.SubPOI_Teal,
        SpatialAnchorManager.PlacementMode.SubPOI_Purple,
        SpatialAnchorManager.PlacementMode.SubPOI_Amber
    };

    // Which POI index owns each anchor slot (-1 = is a POI itself)
    private readonly int[] _parentPOIIndex = {
        -1, -1, -1,  // POIs
         0,  0,  0,  // Uncommon Press SubPOIs
         1,  1,  1,  // Columbian Press SubPOIs
         2,  2,  2   // Display Case SubPOIs
    };

    private readonly Dictionary<int, POIAnchor> _placedPOIs = new();

    private int  _currentIndex = 0;
    private bool _aWasPressed  = false;
    private bool _allDone      = false;

    void Start()
    {
        if (setupMode)
        {
            if (eraseAllOnStart)
            {
                SpatialAnchorManager.Instance.EraseAllAnchors();
                Debug.Log("[PlacementStatusDisplay] Erased all existing anchors.");
            }

            // During placement we force static so every panel is visible
            // and you can verify what you are placing.
            UserContextManager.Instance.SetAdaptiveMode(false);
            SetCurrent();
            UpdateDisplay();
        }
        else
        {
            // Study run — do NOT override the mode here. Whether the run is
            // adaptive or static is decided by the "isAdaptiveMode" checkbox
            // on the UserContextManager object in the Inspector.
            gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!setupMode || _allDone) return;

        // A button — advance to next anchor
        var devices = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller,
            devices);

        if (devices.Count > 0)
        {
            devices[0].TryGetFeatureValue(CommonUsages.primaryButton, out bool aButton);
            if (aButton && !_aWasPressed)
            {
                _aWasPressed = true;
                Advance();
            }
            if (!aButton) _aWasPressed = false;
        }

        // Force all placed SubPOIs to show detail canvas + arrow in setup mode
        // so you can verify arrow placement against the physical object
        SubPOIAnchor[] allSubs = FindObjectsOfType<SubPOIAnchor>();
        foreach (var sub in allSubs)
        {
            sub.EnableGaze(false);
            sub.ForceShowDetail();
        }
    }

    private void SetCurrent()
    {
        if (_currentIndex >= _names.Length) return;

        SpatialAnchorManager.Instance.CurrentPlacementMode = _modes[_currentIndex];
        SpatialAnchorManager.Instance.SetPendingContent(
            _names[_currentIndex],
            _bodies[_currentIndex],
            _types[_currentIndex]);

        // Tell SpatialAnchorManager which POI owns the upcoming SubPOIs
        int parentIdx = _parentPOIIndex[_currentIndex];
        if (parentIdx >= 0 && _placedPOIs.TryGetValue(parentIdx, out POIAnchor parentPOI))
            SpatialAnchorManager.Instance.SetLastPlacedPOI(parentPOI);
    }

    private void Advance()
    {
        // Before moving on, register the POI that was just placed
        if (_currentIndex < _names.Length && _types[_currentIndex] == "POI")
        {
            POIAnchor[] allPOIs = FindObjectsOfType<POIAnchor>();
            foreach (var poi in allPOIs)
            {
                if (poi.poiName == _names[_currentIndex] && !_placedPOIs.ContainsValue(poi))
                {
                    _placedPOIs[_currentIndex] = poi;
                    Debug.Log($"[PSD] Registered POI [{_currentIndex}]: {poi.poiName}");
                    break;
                }
            }
        }

        _currentIndex++;

        if (_currentIndex >= _names.Length)
        {
            _allDone = true;
            if (statusText)
                statusText.text = "ALL 12 ANCHORS PLACED\nDisable setup mode before study";
            return;
        }

        SetCurrent();
        UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        if (_currentIndex >= _names.Length) return;

        string mode = _types[_currentIndex] == "POI" ? "POI" :
            _modes[_currentIndex] == SpatialAnchorManager.PlacementMode.SubPOI_Teal   ? "SubPOI TEAL"   :
            _modes[_currentIndex] == SpatialAnchorManager.PlacementMode.SubPOI_Purple ? "SubPOI PURPLE"  :
            "SubPOI AMBER";

        // Show which POI group the current SubPOI belongs to
        string parentInfo = "";
        int parentIdx = _parentPOIIndex[_currentIndex];
        if (parentIdx >= 0)
            parentInfo = $"FOR: {_names[parentIdx]}\n";

        if (statusText)
            statusText.text =
                $"[{_currentIndex + 1}/12]\n"         +
                $"MODE: {mode}\n"                      +
                $"PLACE: {_names[_currentIndex]}\n"    +
                parentInfo                             +
                $"\nTrigger = Place\n"                 +
                $"A = Advance\n"                       +
                $"B = Undo\n\n"                        +
                $"SETUP MODE ON";
    }
}