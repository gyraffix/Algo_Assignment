using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class PlayerController : MonoBehaviour
{
    NavMeshAgent agent;
    public static PlayerController instance;

    private void Start()
    {
        instance = this;
        agent = GetComponent<NavMeshAgent>();
    }

    public void SetPosition(Vector3 position)
    {
        transform.position = position;
    }

    public void MoveOnPath(List<Vector2Int> path)
    {
        StopAllCoroutines();
        StartCoroutine(MoveList(path));
    }

    private IEnumerator MoveList(List<Vector2Int> path)
    {
        
        foreach (var dest in path)
        {
            agent.destination = new Vector3(dest.x + 0.5f, 0, dest.y +0.5f);
            yield return new WaitForSeconds(.5f);
            
        }
    }

    public void MoveToPosition(Vector3 dest)
    {
        agent.destination = dest;
    }
}
