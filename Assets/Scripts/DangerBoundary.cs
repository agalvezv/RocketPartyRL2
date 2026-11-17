using UnityEngine;

public class DangerBoundary : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        CollisionHandler handler = other.GetComponentInParent<CollisionHandler>();
        if (handler == null || !handler.CompareTag("Player"))
        {
            return;
        }

        handler.StartCrashSequence();
    }
}
