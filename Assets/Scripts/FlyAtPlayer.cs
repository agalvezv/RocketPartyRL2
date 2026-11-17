using Unity.VisualScripting;
using UnityEngine;

public class FlyAtPlayer : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] float timed_fling = 0.0f;
    [SerializeField] float closure_speed = 0.0f;

    Vector3 playerPosition;

    [SerializeField] Transform trans_player_selected;

    bool set;

    void Start()
    {
        set = false;
       
    }

    // Update is called once per frame
    void Update()
    {

        if (Time.time > timed_fling)
        {
            if(set != true)
            {
                if (trans_player_selected != null)
                {
                    playerPosition = trans_player_selected.transform.position;
                }
                
                set = true;
            }
            
            ReachPlayer();


        }

        
        DestroyProjectile();

        

        
    }

    void ReachPlayer()
    {
        if (transform.position != playerPosition)
        {
            transform.position = Vector3.MoveTowards(transform.position, playerPosition, closure_speed * Time.deltaTime);

        }
    }

    void DestroyProjectile()
    {
        if(trans_player_selected != null)
        {
            if (transform.position == playerPosition)
            {
                Destroy(gameObject);

            }

        }

    }

    private void OnCollisionEnter(Collision other)
    {
        if (other.gameObject.CompareTag("Player"))
        {
            CollisionHandler handler = other.gameObject.GetComponentInParent<CollisionHandler>();
            if (handler != null)
                handler.StartCrashSequence();
            else
                Destroy(other.gameObject);
        }
        
    }
}
