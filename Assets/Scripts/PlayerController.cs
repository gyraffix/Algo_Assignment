using UnityEngine;
using UnityEngine.AI;

public class PlayerController : MonoBehaviour
{
    NavMeshAgent agent;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    public void SetPosition(Vector3 position)
    {
        transform.position = position;
    }


    public void MoveToPosition(Vector3 dest)
    {
        agent.destination = dest;
    }
}
