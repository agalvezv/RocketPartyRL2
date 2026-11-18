using UnityEngine;
using UnityEngine.Serialization;

public class Dropper : MonoBehaviour
{
    [Tooltip("Seconds this copy stays inactive before it drops.")]
    [FormerlySerializedAs("timed_drop")]
    [SerializeField] float dropInterval = 3f;

    [Tooltip("Seconds after the drop before the object returns to the start and waits again.")]
    [SerializeField] float repeatInterval = 5f;

    MeshRenderer dropMeshRenderer;
    Rigidbody dropRigidBody;
    Collider dropCollider;

    Vector3 startPosition;
    Quaternion startRotation;
    string startTag;
    Color startColor;

    bool cycleStarted;
    bool hasDropped;
    float timer;

    public bool HasDropped => hasDropped;
    public float CycleSeconds => dropInterval + repeatInterval;
    public float SecondsUntilDrop => hasDropped ? 0f : Mathf.Max(0f, dropInterval - timer);

    void Awake()
    {
        dropMeshRenderer = GetComponent<MeshRenderer>();
        dropRigidBody = GetComponent<Rigidbody>();
        dropCollider = GetComponent<Collider>();
    }

    void Start()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        startTag = gameObject.tag;
        startColor = dropMeshRenderer != null ? dropMeshRenderer.sharedMaterial.color : Color.white;
        cycleStarted = true;
        BeginCycle();
    }

    public void ResetState()
    {
        if (cycleStarted)
        {
            BeginCycle();
        }
    }

    void BeginCycle()
    {
        transform.SetPositionAndRotation(startPosition, startRotation);
        gameObject.tag = startTag;
        if (dropMeshRenderer != null)
        {
            dropMeshRenderer.material.color = startColor;
        }

        hasDropped = false;
        timer = 0f;
        SetWaiting();
    }

    void FixedUpdate()
    {
        if (!cycleStarted)
        {
            return;
        }

        timer += Time.fixedDeltaTime;

        if (!hasDropped)
        {
            if (timer >= Mathf.Max(0f, dropInterval))
            {
                Drop();
                hasDropped = true;
                timer = 0f;
            }
        }
        else if (timer >= Mathf.Max(0f, repeatInterval))
        {
            BeginCycle();
        }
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
}
