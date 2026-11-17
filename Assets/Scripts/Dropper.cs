using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public class Dropper : MonoBehaviour
{
    [Tooltip("Seconds this copy stays inactive before it drops.")]
    [FormerlySerializedAs("timed_drop")]
    [SerializeField] float dropInterval = 3f;

    [Tooltip("Seconds after this copy drops before the next inactive copy appears at the start.")]
    [SerializeField] float repeatInterval = 5f;

    MeshRenderer dropMeshRenderer;
    Rigidbody dropRigidBody;
    Collider dropCollider;

    Vector3 startPosition;
    Quaternion startRotation;
    string startTag;
    Color startColor;

    Coroutine cycle;
    bool spawnedNext;
    bool cycleStarted;

    void Awake()
    {
        dropMeshRenderer = GetComponent<MeshRenderer>();
        dropRigidBody = GetComponent<Rigidbody>();
        dropCollider = GetComponent<Collider>();
    }

    void Start()
    {
        if (cycleStarted)
        {
            return;
        }

        Color color = dropMeshRenderer != null ? dropMeshRenderer.sharedMaterial.color : Color.white;
        BeginCycle(transform.position, transform.rotation, gameObject.tag, color);
    }

    void BeginCycle(Vector3 position, Quaternion rotation, string originalTag, Color originalColor)
    {
        if (cycle != null)
        {
            StopCoroutine(cycle);
        }

        startPosition = position;
        startRotation = rotation;
        startTag = originalTag;
        startColor = originalColor;
        spawnedNext = false;
        cycleStarted = true;

        transform.SetPositionAndRotation(startPosition, startRotation);
        gameObject.tag = startTag;
        if (dropMeshRenderer != null)
        {
            dropMeshRenderer.material.color = startColor;
        }

        SetWaiting();
        cycle = StartCoroutine(DropThenRepeat());
    }

    IEnumerator DropThenRepeat()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, dropInterval));
        Drop();
        yield return new WaitForSeconds(Mathf.Max(0f, repeatInterval));
        SpawnNext();
    }

    void SetWaiting()
    {
        dropMeshRenderer.enabled = false;

        if (dropCollider != null)
        {
            dropCollider.enabled = false;
        }

        dropRigidBody.useGravity = false;
        if (!dropRigidBody.isKinematic)
        {
            dropRigidBody.linearVelocity = Vector3.zero;
            dropRigidBody.angularVelocity = Vector3.zero;
        }

        dropRigidBody.isKinematic = true;
    }

    void Drop()
    {
        dropMeshRenderer.enabled = true;

        if (dropCollider != null)
        {
            dropCollider.enabled = true;
        }

        dropRigidBody.isKinematic = false;
        dropRigidBody.useGravity = true;
    }

    void SpawnNext()
    {
        if (spawnedNext)
        {
            return;
        }

        spawnedNext = true;

        Dropper next = Instantiate(this, startPosition, startRotation);
        next.BeginCycle(startPosition, startRotation, startTag, startColor);
        Destroy(gameObject);
    }
}
