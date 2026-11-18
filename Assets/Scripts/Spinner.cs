using UnityEngine;

public class Spinner : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    [Tooltip("Float Variable")]
    [SerializeField] float x_rot_modifier = 0.0f;
    [Tooltip("Float Variable")]
    [SerializeField] float y_rot_modifier = 0.0f;
    [Tooltip("Float Variable")]
    [SerializeField] float z_rot_modifier = 0.0f;

    void Start()
    {

    }

    // Update is called once per frame
    void FixedUpdate()
    {
        RotateObject();
    }

    void RotateObject()
    {
        float x_rotation_speed = x_rot_modifier * Time.fixedDeltaTime;
        float y_rotation_speed = y_rot_modifier * Time.fixedDeltaTime;
        float z_rotation_speed = z_rot_modifier * Time.fixedDeltaTime;

        transform.Rotate(x_rotation_speed, y_rotation_speed, z_rotation_speed);


    }

    public Vector3 SpinDegreesPerSecond
    {
        get { return new Vector3(x_rot_modifier, y_rot_modifier, z_rot_modifier); }
    }
}
