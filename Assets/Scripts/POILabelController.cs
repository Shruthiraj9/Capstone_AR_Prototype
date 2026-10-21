using UnityEngine;
using TMPro;

public class POILabelController : MonoBehaviour
{
    public Transform cameraTransform;
    public TextMeshPro textMesh;

    void Start()
    {
        if (cameraTransform == null)
            cameraTransform = Camera.main.transform;

        if (textMesh == null)
            textMesh = GetComponent<TextMeshPro>();
    }

    void Update()
    {
        FaceCamera();
    }

    void FaceCamera()
    {
        if (cameraTransform == null) return;

        Vector3 dir = transform.position - cameraTransform.position;

        if (dir != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(dir);
    }
}