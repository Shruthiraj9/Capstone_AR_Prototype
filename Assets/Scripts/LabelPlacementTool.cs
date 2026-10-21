using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;
using System.IO;
using TMPro;

public class LabelPlacementTool : MonoBehaviour
{
    [Header("Controller - Drag Right Controller here")]
    public Transform rightControllerTransform;

    [Header("UI - Drag InstructionText here")]
    public TMP_Text instructionText;

    [Header("Ray Settings")]
    public float rayLength = 3f;
    public Color rayColor = Color.green;

    private struct LabelTarget
    {
        public string displayName;
        public string poiPath;
        public bool isSubPOI;
    }

    private LabelTarget[] targets = new LabelTarget[]
    {
        new LabelTarget { displayName = "Baseball Display Case",    poiPath = "POI_Baseball_Case",                          isSubPOI = false },
        new LabelTarget { displayName = "Jersey",                   poiPath = "POI_Baseball_Case/Jersey",                   isSubPOI = true  },
        new LabelTarget { displayName = "Bat",                      poiPath = "POI_Baseball_Case/Bat",                      isSubPOI = true  },
        new LabelTarget { displayName = "Ball",                     poiPath = "POI_Baseball_Case/Ball",                     isSubPOI = true  },
        new LabelTarget { displayName = "Theatre Costume Case",     poiPath = "POI_Theatre_Costume_Case",                   isSubPOI = false },
        new LabelTarget { displayName = "Boots",                    poiPath = "POI_Theatre_Costume_Case/Boots",             isSubPOI = true  },
        new LabelTarget { displayName = "Pink Hat",                 poiPath = "POI_Theatre_Costume_Case/PinkHat",           isSubPOI = true  },
        new LabelTarget { displayName = "Black Hat",                poiPath = "POI_Theatre_Costume_Case/BlackHat",          isSubPOI = true  },
        new LabelTarget { displayName = "Bob Photo",                poiPath = "POI_Theatre_Costume_Case/BobPhoto",          isSubPOI = true  },
        new LabelTarget { displayName = "NTD Report",               poiPath = "POI_Theatre_Costume_Case/NTDReport",         isSubPOI = true  },
        new LabelTarget { displayName = "Pamphlet",                 poiPath = "POI_Theatre_Costume_Case/Pamphlet",          isSubPOI = true  },
        new LabelTarget { displayName = "Literature & Poetry Case", poiPath = "POI_Literature_Poetry_Case",                 isSubPOI = false },
        new LabelTarget { displayName = "Island of Silence",        poiPath = "POI_Literature_Poetry_Case/IslandOfSilence", isSubPOI = true  },
        new LabelTarget { displayName = "Photo",                    poiPath = "POI_Literature_Poetry_Case/Photo",           isSubPOI = true  },
        new LabelTarget { displayName = "Allen Ginsberg",           poiPath = "POI_Literature_Poetry_Case/AllenGinsberg",   isSubPOI = true  },
        new LabelTarget { displayName = "Fava Armor Costume",       poiPath = "POI_Fava_Armor_Costume",                    isSubPOI = false },
        new LabelTarget { displayName = "West Side Story Model",    poiPath = "POI_WestSideStory_SetModel",                isSubPOI = false },
        new LabelTarget { displayName = "Lip Service Wall",         poiPath = "POI_LipService_Wall",                       isSubPOI = false },
        new LabelTarget { displayName = "Hands in Motion Wall",     poiPath = "POI_HandsInMotion_Wall",                    isSubPOI = false },
    };

    private int currentIndex = 0;
    private bool triggerWasPressed = false;
    private bool aWasPressed = false;
    private bool bWasPressed = false;
    private string saveFilePath;
    private Transform[] poiTransforms;
    private LineRenderer lineRenderer;
    private GameObject hitDot;

    void Start()
    {
        saveFilePath = Application.persistentDataPath + "/label_positions.txt";

        // Auto-find controller if not assigned
        if (rightControllerTransform == null)
        {
            GameObject rc = GameObject.Find("Right Controller");
            if (rc != null)
                rightControllerTransform = rc.transform;
            else
                Debug.LogError("LabelPlacementTool: Right Controller not found!");
        }

        // Resolve all POI transforms
        poiTransforms = new Transform[targets.Length];
        for (int i = 0; i < targets.Length; i++)
        {
            poiTransforms[i] = FindByPath(targets[i].poiPath);
            if (poiTransforms[i] == null)
                Debug.LogWarning("LabelPlacementTool: NOT FOUND: " + targets[i].poiPath);
            else
                Debug.Log("LabelPlacementTool: Found: " + targets[i].poiPath);
        }

        // Create visible ray line renderer
        GameObject lineObj = new GameObject("PlacementRay");
        lineRenderer = lineObj.AddComponent<LineRenderer>();
        lineRenderer.startWidth = 0.005f;
        lineRenderer.endWidth = 0.005f;
        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;
        lineRenderer.material = new Material(Shader.Find("Unlit/Color"));
        lineRenderer.material.color = rayColor;

        // Create red dot at ray tip
        hitDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hitDot.transform.localScale = Vector3.one * 0.04f;
        Destroy(hitDot.GetComponent<Collider>());
        var dotMat = new Material(Shader.Find("Unlit/Color"));
        dotMat.color = Color.red;
        hitDot.GetComponent<MeshRenderer>().material = dotMat;

        AppendToFile("===== PLACEMENT SESSION STARTED =====");
        UpdateDisplay();
        Debug.Log("LabelPlacementTool: Ready. " + targets.Length + " targets.");
    }

    Transform FindByPath(string path)
    {
        string[] parts = path.Split('/');
        GameObject root = GameObject.Find(parts[0]);
        if (root == null) return null;
        Transform current = root.transform;
        for (int i = 1; i < parts.Length; i++)
        {
            current = current.Find(parts[i]);
            if (current == null) return null;
        }
        return current;
    }

    void Update()
    {
        UpdateRayVisual();
        HandleInput();
    }

    void UpdateRayVisual()
    {
        if (rightControllerTransform == null || lineRenderer == null) return;

        Vector3 origin = rightControllerTransform.position;
        Vector3 tip = origin + rightControllerTransform.forward * rayLength;

        Ray ray = new Ray(origin, rightControllerTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayLength))
            tip = hit.point;

        lineRenderer.SetPosition(0, origin);
        lineRenderer.SetPosition(1, tip);

        if (hitDot != null)
            hitDot.transform.position = tip;
    }

    Vector3 GetPlacementPoint()
    {
        if (rightControllerTransform == null) return Vector3.zero;

        Ray ray = new Ray(rightControllerTransform.position, rightControllerTransform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayLength))
            return hit.point;

        return rightControllerTransform.position + rightControllerTransform.forward * rayLength;
    }

    void HandleInput()
    {
        if (currentIndex >= targets.Length) return;

        List<InputDevice> devices = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller, devices);
        if (devices.Count == 0) return;
        InputDevice device = devices[0];

        // TRIGGER = place + advance
        if (device.TryGetFeatureValue(CommonUsages.trigger, out float triggerVal))
        {
            bool pressed = triggerVal > 0.8f;
            if (pressed && !triggerWasPressed)
            {
                PlaceCurrent();
                currentIndex++;
                UpdateDisplay();
            }
            triggerWasPressed = pressed;
        }

        // A = skip + advance
        if (device.TryGetFeatureValue(CommonUsages.primaryButton, out bool aPressed))
        {
            if (aPressed && !aWasPressed)
            {
                currentIndex++;
                UpdateDisplay();
            }
            aWasPressed = aPressed;
        }

        // B = go back
        if (device.TryGetFeatureValue(CommonUsages.secondaryButton, out bool bPressed))
        {
            if (bPressed && !bWasPressed && currentIndex > 0)
            {
                currentIndex--;
                UpdateDisplay();
            }
            bWasPressed = bPressed;
        }
    }

    void PlaceCurrent()
    {
        Vector3 point = GetPlacementPoint();
        if (poiTransforms[currentIndex] != null)
        {
            poiTransforms[currentIndex].position = point;
            string entry = targets[currentIndex].poiPath + ": (" +
                point.x.ToString("F3") + ", " +
                point.y.ToString("F3") + ", " +
                point.z.ToString("F3") + ")";
            AppendToFile("PLACED >> " + entry);
            Debug.Log("LabelPlacementTool: Placed " + entry);
        }
        else
        {
            Debug.LogWarning("LabelPlacementTool: Null transform for " + targets[currentIndex].displayName);
        }
    }

    void UpdateDisplay()
    {
        if (instructionText == null)
        {
            Debug.LogWarning("LabelPlacementTool: instructionText not assigned!");
            return;
        }

        if (currentIndex >= targets.Length)
        {
            instructionText.text =
                "<b>ALL DONE!</b>\n\n" +
                "All " + targets.Length + " POIs placed.\n\n" +
                "Reconnect USB and run:\nadb pull .../label_positions.txt";
            if (lineRenderer != null) lineRenderer.enabled = false;
            if (hitDot != null) hitDot.SetActive(false);
            AppendToFile("===== ALL DONE =====");
            return;
        }

        LabelTarget t = targets[currentIndex];
        string type = t.isSubPOI
            ? "<color=#00FFFF>[SUB-POI]</color>"
            : "<color=#FFFF00>[PARENT POI]</color>";

        instructionText.text =
            type + "\n" +
            "<b>" + t.displayName + "</b>" +
            "\n\nPoint ray at where\nthe label should float\n\n" +
            "<color=#00FF00>TRIGGER</color> = Place\n" +
            "<color=#FFFFFF>A</color> = Skip\n" +
            "<color=#FFFFFF>B</color> = Go back\n\n" +
            "<b>" + (currentIndex + 1) + " / " + targets.Length + "</b>";
    }

    void AppendToFile(string text)
    {
        try { File.AppendAllText(saveFilePath, text + "\n"); }
        catch (System.Exception e) { Debug.LogWarning("LabelPlacementTool: File write failed: " + e.Message); }
    }
}