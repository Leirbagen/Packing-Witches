using UnityEngine;

[System.Serializable]
public class OrbitCamera
{
    [SerializeField] private float orbitSpeed = 200f;
    [SerializeField] private float zoomSpeed = 1f;
    [SerializeField] private float minPitch = 15f;
    [SerializeField] private float maxPitch = 85f;
    [SerializeField] private float minDistance = 0.6f;
    [SerializeField] private float maxDistance = 2.5f;
    [SerializeField] private float minHeightAboveTable = 0.15f;
    [SerializeField] private float pivotHeight = 0.2f;
    private Vector3 pivot;
    private float floorY;
    private float yaw;
    private float pitch;
    private float distance;
    private Vector3 startPosition;
    private Quaternion startRotation;

    public void Begin(Transform camTransform, Vector3 tableSurface)
    {
        startPosition = camTransform.position;
        startRotation = camTransform.rotation;
        pivot = tableSurface + Vector3.up * pivotHeight;
        floorY = tableSurface.y;
        Vector3 offset = startPosition - pivot;
        distance = Mathf.Clamp(offset.magnitude, minDistance, maxDistance);
        pitch = maxPitch;
        yaw = camTransform.eulerAngles.y + 180f;
    }

    public void Tick(Transform camTransform)
    {
        if (Input.GetMouseButton(1)) //change for the rewired option
        {
            yaw += Input.GetAxis("Mouse X") * orbitSpeed * Time.deltaTime;
            pitch -= Input.GetAxis("Mouse Y") * orbitSpeed * Time.deltaTime;
        }
        distance -= Input.mouseScrollDelta.y * zoomSpeed * 0.1f;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);
        Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * (Quaternion.Euler(-pitch, 0f, 0f) * Vector3.forward);
        Vector3 position = pivot + direction * distance;
        float minY = floorY + minHeightAboveTable;
        if (position.y < minY)
        {
            position.y = minY;
        }
        camTransform.position = position;
        camTransform.rotation = Quaternion.LookRotation(pivot - position, Vector3.up);
    }

    public void Restore(Transform camTransform)
    {
        camTransform.SetPositionAndRotation(startPosition, startRotation);
    }
}