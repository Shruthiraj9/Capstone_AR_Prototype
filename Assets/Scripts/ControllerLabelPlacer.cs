using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;

public class ControllerLabelPlacer : MonoBehaviour
{
    public float rayLength = 5f;

    private GameObject currentLabel;
    private LineRenderer line;

    void Start()
    {
        // Create visible ray
        GameObject rayObj = new GameObject("ControllerRay");
        line = rayObj.AddComponent<LineRenderer>();
        line.startWidth = 0.005f;
        line.endWidth = 0.005f;
        line.positionCount = 2;
        line.material = new Material(Shader.Find("Unlit/Color"));
        line.material.color = Color.green;
    }

    void Update()
    {
        DrawRay();
        HandleInput();
    }

    void DrawRay()
    {
        Vector3 origin = transform.position;
        Vector3 direction = transform.forward;

        line.SetPosition(0, origin);
        line.SetPosition(1, origin + direction * rayLength);
    }

    void HandleInput()
    {
        List<InputDevice> devices = new List<InputDevice>();
        InputDevices.GetDevicesWithCharacteristics(
            InputDeviceCharacteristics.Right | InputDeviceCharacteristics.Controller,
            devices
        );

        if (devices.Count == 0) return;

        InputDevice device = devices[0];

        if (device.TryGetFeatureValue(CommonUsages.trigger, out float trigger))
        {
            if (trigger > 0.8f)
            {
                PlaceLabel();
            }
        }
    }

    void PlaceLabel()
    {
        Ray ray = new Ray(transform.position, transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, rayLength))
        {
            GameObject hitObj = hit.collider.gameObject;

            if (hitObj.CompareTag("POI"))
            {
                Transform label = hitObj.transform.Find("Label");

                if (label != null)
                {
                    label.position = hit.point + Vector3.up * 0.05f;
                    label.gameObject.SetActive(true);
                }
            }
        }
    }
}