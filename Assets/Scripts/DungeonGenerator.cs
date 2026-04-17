using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using static DungeonGenerator;
using NaughtyAttributes;
using TMPro;
using NUnit.Framework.Interfaces;
using UnityEditor.Experimental.GraphView;
using UnityEditor.MemoryProfiler;
using UnityEditor.UIElements;
using Unity.AI.Navigation;
using UnityEngine.Events;
using System.Runtime.CompilerServices;

public class Graph<T>
{
    public Dictionary<T, List<T>> adjacencyList;

    public int nodeCount;

    public Graph()
    {
        adjacencyList = new Dictionary<T, List<T>>();
    }

    public void AddNode(T node)
    {
        if (!adjacencyList.ContainsKey(node))
            adjacencyList.Add(node, new List<T>());
        nodeCount++;
    }

    public void AddEdge(T fromNode, T toNode)
    {
        if (adjacencyList.ContainsKey(fromNode) && adjacencyList.ContainsKey(toNode))
        {
            if (!adjacencyList[fromNode].Contains(toNode))
            {
                adjacencyList[fromNode].Add(toNode);
                adjacencyList[toNode].Add(fromNode);
            }
            else Debug.Log("Nodes already connected");
        }
        else Debug.Log("Node does not exist");

    }

    public bool ContainsNode(T node)
    {
        return adjacencyList.ContainsKey(node);
    }
    public void RemoveNode(T node)
    {
        if (adjacencyList.ContainsKey(node))
        {
            foreach (var item in GetNeighbors(node))
            {
                RemoveEdge(node, item);
            }
            adjacencyList.Remove(node);
        }
        nodeCount--;
    }
    public void RemoveEdge(T fromNode, T toNode)
    {
        if (adjacencyList.ContainsKey(fromNode))
        {
            adjacencyList[fromNode].Remove(toNode);
        }
        if (adjacencyList.ContainsKey(toNode))
        {
            adjacencyList[toNode].Remove(fromNode);
        }
    }
    public List<T> GetNeighbors(T node)
    {
       return new List<T>(adjacencyList[node]);
    }

    public void PrintGraph()
    {
        foreach (T node in adjacencyList.Keys)
        {
            Debug.Log("Node: " + node + "\n Connections:\n");
            foreach (T connection in adjacencyList[node])
            {
                Debug.Log(connection);
            }
        }
    }
    /*
    public void Copy(Graph<T> g)
    {
        
    }
    */
}


public class DungeonGenerator : MonoBehaviour
{
    #region Room and Door Definitions
    public class Room
    {
        public int width { get; }
        public int height { get; }
        public int posX { get; }
        public int posY { get; }
        public int area { get; }

        public RectInt roomRect { get; }

        public List<Door> doors { get; }
        public List<Room> connectedRooms { get; }



        public Room(int pWidth, int pHeight, int pPosX, int pPosY)
        {
            width = pWidth;
            height = pHeight;

            posX = pPosX;
            posY = pPosY;

            area = pHeight * pWidth;

            roomRect = new RectInt(pPosX, pPosY, pWidth, pHeight);
            doors = new List<Door>();
            connectedRooms = new List<Room>();
        }
    }

    public class Door
    {
        public int posX { get; }
        public int posY { get; }
        public Room roomA { get; }
        public Room roomB { get; }
        public RectInt doorRect { get; }

        public Door(int posX, int posY, Room roomA, Room roomB)
        {
            this.posX = posX;
            this.posY = posY;
            this.roomA = roomA;
            this.roomB = roomB;

            doorRect = new RectInt(posX, posY, 1, 1);
        }

        public Door(int posX, int posY, int width, int height, Room roomA, Room roomB)
        {
            this.posX = posX;
            this.posY = posY;
            this.roomA = roomA;
            this.roomB = roomB;

            doorRect = new RectInt(posX, posY, width, height);
        }
    }
    #endregion

    #region Variables
    private enum GenerationMode { Instant, Automatic, Manual };
    [SerializeField]
    private GenerationMode generationMode;

    [SerializeField]
    private Vector2Int StartingRoomSize;
    private Room startRoom;

    private Room currentRoom;
    private List<Room> rooms = new();
    private List<Room> doneRooms = new();
    private List<RectInt> walls = new();

    private bool splitHorizontally;

    [SerializeField]
    private int minimumRoomSize;
    [SerializeField]
    private int maximumRooms;

    [SerializeField]
    [UnityEngine.Range(0, 1000000000)] private int seed;

    private List<Door> doors = new List<Door>();
    [SerializeField]
    private bool randomDoorSizes;

    private Graph<RectInt> dungeonGraph;
    private RectInt[] currentEdge = new RectInt[2];
    private bool graphDone;

    private HashSet<RectInt> connectionList = new();
    private bool searchDone;
    private enum SearchMode {BFS, DFS}
    [SerializeField] 
    private SearchMode searchMode;

    private bool removingDone;
    private int roomsRemoved;
    [SerializeField][UnityEngine.Range(0, 100)] 
    private int percentageOfRoomsToRemove;

    [SerializeField] 
    private GameObject wallPrefab;
    [SerializeField] 
    private GameObject floorPrefab;


    private HashSet<Vector2Int> occupiedWalls;
    private HashSet<Vector2Int> occupiedDoors;

    private GameObject wallParent;
    private GameObject floorParent;

    private Dictionary<Vector2Int, List<Vector2Int>> floorDictionary;

    private Ray LastClick;
    private Vector3 LastPoint;
    private LayerMask layerMask;

    [SerializeField] 
    private NavMeshSurface navSurface;

    private enum PathFindingMode {NavMesh, BFS}

    [SerializeField] private PathFindingMode pathFindingMode;

    [SerializeField]
    private UnityEvent<Vector3> OnClick;
    [SerializeField]
    private UnityEvent<Vector3> SetPlayerStartPosition;
    #endregion

    #region Start and Restart
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        layerMask = LayerMask.GetMask("Floor");
        occupiedWalls = new();
        floorDictionary = new();
        startRoom = new Room(StartingRoomSize.x, StartingRoomSize.y, 0, 0);
        UnityEngine.Random.InitState(seed);
        rooms.Add(startRoom);
        dungeonGraph = new();
        graphDone = false;
        searchDone = false;
        removingDone = false;
        wallParent = new GameObject("Walls");
        floorParent = new GameObject("Floors");
        roomsRemoved = 0;
        StopAllCoroutines();
        StartCoroutine(GenerateDungeon());
    }

    [Button(enabledMode: EButtonEnableMode.Playmode)]
    public void RemakeDungeon()
    {
        StopAllCoroutines();
        Destroy(wallParent);
        Destroy(floorParent);
        UnityEngine.Random.InitState(seed);
        doors.Clear();
        doneRooms.Clear();
        rooms.Clear();
        walls.Clear();
        graphDone = false;
        currentRoom = null;
        currentEdge = new RectInt[2];
        searchDone = false;
        removingDone = false;
        roomsRemoved = 0;
        startRoom = new Room(StartingRoomSize.x, StartingRoomSize.y, 0, 0);
        rooms.Add(startRoom);
        dungeonGraph = new();
        occupiedWalls.Clear();
        floorDictionary.Clear();
        wallParent = new GameObject("Walls");
        floorParent = new GameObject("Floors");
        StartCoroutine(GenerateDungeon());
    }
    #endregion

    #region Room Splitting
    // This method checks if the given room is able to be split, putting it in the list for done rooms if not.
    public void CheckRoom(Room room)
    {
        if (room.width >= minimumRoomSize * 2 || room.height >= minimumRoomSize * 2)
        {
            rooms.Add(room);
        }
        else
        {
            doneRooms.Add(room);
        }

    }
    public void BifurcateVertical(Room room)
    {
        int splitPoint = UnityEngine.Random.Range(minimumRoomSize, room.width + 1 - minimumRoomSize);

        Room roomA = new Room(splitPoint + 1, room.height, room.posX, room.posY);
        Room roomB = new Room(room.width - splitPoint, room.height, room.posX + splitPoint, room.posY);

        CheckRoom(roomA);
        CheckRoom(roomB);

        rooms.Remove(room);

    }
    public void BifurcateHorizontal(Room room)
    {
        int splitPoint = UnityEngine.Random.Range(minimumRoomSize, room.height + 1 - minimumRoomSize);

        Room roomA = new Room(room.width, splitPoint + 1, room.posX, room.posY);
        Room roomB = new Room(room.width, room.height - splitPoint, room.posX, room.posY + splitPoint);

        CheckRoom(roomA);
        CheckRoom(roomB);

        rooms.Remove(room);

    }
    public void SplitRoom()
    {
        Room room = rooms[0];

        if (room.width >= minimumRoomSize * 2 && room.height >= minimumRoomSize * 2)
        {
            if (UnityEngine.Random.Range(0, 2) < 1)
                splitHorizontally = false;

            else splitHorizontally = true;
        }
        else if (room.height >= minimumRoomSize * 2)
        {
            splitHorizontally = true;
        }
        else
        {
            splitHorizontally = false;
        }
       

        if (splitHorizontally)
        {
            BifurcateHorizontal(room);
        }
        else
        {
            BifurcateVertical(room);
        }


    }
    #endregion

    #region Door Creation
    public void CreateDoors(Room roomA)
    {
        foreach (Room roomB in doneRooms)
        {
            // Only Continues if rooms actually intersect.
            
            if (!AlgorithmsUtils.Intersects(roomA.roomRect, roomB.roomRect) || roomA == roomB)
            {
                continue;
            }

            // Only Continues if the rooms aren't already connected by door

            if (roomB.connectedRooms.Contains(roomA))
            {
                continue;
            }

            RectInt intersect = AlgorithmsUtils.Intersect(roomA.roomRect, roomB.roomRect);
            int intersectArea = intersect.height * intersect.width;
            // Checks if a door fits in between the rooms

            if (intersectArea < 3)
            {
                continue;
            }

            int doorSize = 1;
            Door newDoor;
            

            //Determines whether a door should be placed along a room's x or y axis
            
            if (intersect.width > intersect.height)
            {
                int doorStart = UnityEngine.Random.Range(intersect.x + 1, intersect.x + intersect.width - 2);
                if (randomDoorSizes)
                {
                    doorSize = UnityEngine.Random.Range(1, intersectArea - (doorStart-intersect.x) - 1);
                }

                newDoor = new Door(
                doorStart,
                intersect.y,
                doorSize,
                1,
                roomA,
                roomB);
            }
            else
            {
                int doorStart = UnityEngine.Random.Range(intersect.y + 1, intersect.y + intersect.height - 2);
                if (randomDoorSizes)
                {
                    doorSize = UnityEngine.Random.Range(1, intersectArea - (doorStart-intersect.y) - 1);
                }

                newDoor = new Door(
                intersect.x,
                doorStart,
                1,
                doorSize,
                roomA,
                roomB);
            }


            //Adds relevant information to lists
            roomA.doors.Add(newDoor);
            roomB.doors.Add(newDoor);
            doors.Add(newDoor);
            roomA.connectedRooms.Add(roomB);
            roomB.connectedRooms.Add(roomA);


            /* 
             * This is code i wrote before i found out about AlgorithmsUtils.Intersect()
             * Oops...
             * 
            if (roomB.posX == roomA.posX + roomA.width - 1)
            {
                newDoor = new Door(
                    roomB.posX,
                    UnityEngine.Random.Range((int)MathF.Max(roomA.posY, roomB.posY), (int)MathF.Min(roomA.posY + roomA.height, roomB.posY + roomB.height)),
                    roomA,
                    roomB);

                roomA.doors.Add(newDoor);
                roomB.doors.Add(newDoor);
                doors.Add(newDoor);
                roomA.connectedRooms.Add(roomB);
                roomB.connectedRooms.Add(roomA);
            }
            else if (roomB.posX + roomB.width - 1 == roomA.posX)
            {
                newDoor = new Door(
                    roomA.posX,
                    UnityEngine.Random.Range((int)MathF.Max(roomA.posY, roomB.posY), (int)MathF.Min(roomA.posY + roomA.height, roomB.posY + roomB.height)),
                    roomA,
                    roomB);

                roomA.doors.Add(newDoor);
                roomB.doors.Add(newDoor);
                doors.Add(newDoor);
                roomA.connectedRooms.Add(roomB);
                roomB.connectedRooms.Add(roomA);
            }
            else if (roomB.posY == roomA.posY + roomA.height - 1)
            {
                newDoor = new Door(UnityEngine.Random.Range((int)MathF.Max(roomA.posX, roomB.posX), (int)MathF.Min(roomA.posX + roomA.width, roomB.posX + roomB.width)),
                    roomB.posY,
                    roomA,
                    roomB);

                roomA.doors.Add(newDoor);
                roomB.doors.Add(newDoor);
                doors.Add(newDoor);
                roomA.connectedRooms.Add(roomB);
                roomB.connectedRooms.Add(roomA);
            }
            else
            {
                newDoor = new Door(UnityEngine.Random.Range((int)MathF.Max(roomA.posX, roomB.posX), (int)MathF.Min(roomA.posX + roomA.width, roomB.posX + roomB.width)),
                    roomA.posY,
                    roomA,
                    roomB);

                roomA.doors.Add(newDoor);
                roomB.doors.Add(newDoor);
                doors.Add(newDoor);
                roomA.connectedRooms.Add(roomB);
                roomB.connectedRooms.Add(roomA);
            }
            */
        }

    }
    #endregion

    #region Graph Generation
    public IEnumerator GenerateGraph()
    {
        foreach (var door in doors)
        {
            dungeonGraph.AddNode(door.doorRect);
            
        }
        foreach (var room in doneRooms)
        {
            currentRoom = room;
            dungeonGraph.AddNode(room.roomRect);
            foreach (var connection in room.doors)
            {
                dungeonGraph.AddEdge(room.roomRect,connection.doorRect);
                if (generationMode != GenerationMode.Instant)
                    yield return new WaitForSeconds(0.02f);
            }
            if (generationMode != GenerationMode.Instant)
                yield return new WaitForSeconds(0.04f);
        }
        currentRoom = null;
        graphDone = true;
    }

    #endregion

    #region Graph Search Algos
    // Breadth-First Search (BFS)
    public IEnumerator BFS(Graph<RectInt> g, RectInt startNode)
    {
        searchDone = false;
        connectionList.Clear();
        Queue<RectInt> toDo = new Queue<RectInt>();
        HashSet<RectInt> done = new();
        toDo.Enqueue(startNode);

        while (toDo.Count > 0)
        {
            RectInt currentNode = toDo.Dequeue();
            //Debug.Log(currentNode);
            currentEdge[0] = currentNode;
            foreach (RectInt neighbour in g.GetNeighbors(currentNode))
            {
                currentEdge[1] = neighbour;
                if (!done.Contains(neighbour))
                {
                    toDo.Enqueue(neighbour);
                }
                
            }
            done.Add(currentNode);
        }
        searchDone = true;
        connectionList = done;
        if (generationMode != GenerationMode.Instant) 
        yield return new WaitForSeconds(0.001f);
    }

    // Depth-First Search (DFS)
    public IEnumerator DFS(Graph<RectInt> g, RectInt startNode)
    {
        searchDone = false;
        connectionList.Clear();
        Stack<RectInt> toDo = new Stack<RectInt>();
        HashSet<RectInt> done = new();
        toDo.Push(startNode);

        while (toDo.Count > 0)
        {
            RectInt currentNode = toDo.Pop();
            currentEdge[0] = currentNode;
            
            foreach (RectInt neighbour in g.GetNeighbors(currentNode))
            {
                currentEdge[1] = neighbour;
                if (!done.Contains(neighbour))
                {
                    toDo.Push(neighbour);
                }      
            }
            done.Add(currentNode);
        }
        searchDone = true;
        connectionList = done;
        if (false)
        {
            yield return new WaitForSeconds(0);
        }
    }
    #endregion

    #region Removing Rooms

    private Room getSmallestRoom(List<Room> toDo)
    {
        Room smallest = toDo[0];
        
        foreach (Room room in toDo) 
        {
            if (room.area < smallest.area)
            {
                smallest = room;
            }
        }


        return smallest;
    }

    private bool TryRemoveSmallestRoom(Graph<RectInt> g)
    {
        int removedNodes = 0;
        Room toRemove = getSmallestRoom(doneRooms);
        currentRoom = toRemove;

        g.RemoveNode(toRemove.roomRect);
        removedNodes++;

        foreach(Door node in toRemove.doors)
        {
            if(g.ContainsNode(node.doorRect))
            {
                g.RemoveNode(node.doorRect);
                removedNodes++;
            }
        }


        if (searchMode == SearchMode.BFS)
        {
            if (toRemove != doneRooms[0])
            StartCoroutine(BFS(g, doneRooms[0].roomRect));
            else StartCoroutine(BFS(g, doneRooms[1].roomRect));

        }
        else
        {
            if (toRemove != doneRooms[0])
                StartCoroutine(DFS(g, doneRooms[0].roomRect));
            else StartCoroutine(DFS(g, doneRooms[1].roomRect));
        }


        Debug.Log("Number of rooms and doors connected to the Starting Room: " + connectionList.Count +
            "\n\nNumber of rooms and doors:\nRooms: " + doneRooms.Count + "\nDoors: " + doors.Count + "\nRemoved: " + removedNodes +"\nTotal: " + (doneRooms.Count + doors.Count - removedNodes));

        if (connectionList.Count == doneRooms.Count + doors.Count - removedNodes)
        {
            doneRooms.Remove(toRemove);
            foreach (Door door in toRemove.doors)
            {
                doors.Remove(door);
            }
            
            return true;
            
        }
        else
        {
            g.AddNode(toRemove.roomRect);
            foreach (Door node in toRemove.doors)
            {
                if (doors.Contains(node))
                {
                    g.AddNode(node.doorRect);

                    g.AddEdge(node.doorRect, node.roomA.roomRect);

                    g.AddEdge(node.doorRect, node.roomB.roomRect);
                }
            }
            
            return false;
        }   
        
    }


    [Button(enabledMode: EButtonEnableMode.Playmode)]
    public void RemoveSmallestRoom()
    {
        if (TryRemoveSmallestRoom(dungeonGraph))
        {
            Debug.Log("Smallest Room Removed");
        }
        else
        {
            removingDone = true;
            Debug.Log("Cant Remove Smallest Room");
        }
    }

    private IEnumerator RemoveSmallestRooms()
    {
        int startingRoomAmount = doneRooms.Count;

        while (!removingDone && startingRoomAmount/(100/percentageOfRoomsToRemove) > roomsRemoved)
        {
            RemoveSmallestRoom();
            roomsRemoved++;
            if (generationMode != GenerationMode.Instant)
            {
                yield return new WaitForSeconds(0.3f);
            }
        }
        removingDone = true;
    }

    [Button(enabledMode: EButtonEnableMode.Playmode)]
    public void AddWalls()
    {
        walls.Clear();
        foreach (Room room in doneRooms)
        {
            walls.Add(new RectInt(room.roomRect.x + 1, room.roomRect.y + 1, room.roomRect.width - 2, room.roomRect.height - 2));
        }
        currentRoom = null;
        currentEdge = new RectInt[2];
    }

    #endregion

    // Update is called once per frame
    void Update()
    {
        DrawRooms();
        DrawGraph();
        CheckPlayerInput();

        if (!LastClick.Equals(null))
        {
            Debug.DrawRay(LastClick.origin,LastClick.direction * 1000);
            DebugExtension.DebugWireSphere(LastPoint);
        }
    }
    
    IEnumerator GenerateDungeon()
    {
        if (generationMode == GenerationMode.Manual)
            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));

        while (rooms.Count > 0 && doneRooms.Count + rooms.Count < maximumRooms)
        {
            SplitRoom();
            if (generationMode != GenerationMode.Instant)
            yield return new WaitForSeconds(0.1f);
        }
        if (rooms.Count > 0)
        {
            foreach (Room room in rooms)
            {
                doneRooms.Add(room);
            }
            rooms.Clear();
        }

        Debug.Log("Room Splitting Done");

        if (generationMode == GenerationMode.Manual)
            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));

        foreach (Room roomA in doneRooms)
        {
            currentRoom = roomA;
            CreateDoors(roomA);
            if (generationMode != GenerationMode.Instant)
                yield return new WaitForSeconds(0.1f);
        }
        currentRoom = null;
        Debug.Log("Creating Doors Done");

        if (generationMode == GenerationMode.Manual)
            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));
        StartCoroutine(GenerateGraph());

        while (!graphDone)
        {
            yield return new WaitForSeconds(0.1f);
        }

        if (generationMode == GenerationMode.Manual)
            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));

        if (searchMode == SearchMode.DFS)
        StartCoroutine(DFS(dungeonGraph, doneRooms[0].roomRect));

        else StartCoroutine(BFS(dungeonGraph, doneRooms[0].roomRect));

        while (!searchDone)
        {
            yield return new WaitForSeconds(0.1f);
        }
        currentEdge = new RectInt[2];

        Debug.Log("Number of rooms and doors connected to the Starting Room: " + connectionList.Count + 
            "\n\nNumber of rooms and doors:\nRooms: " + doneRooms.Count + "\nDoors: " + doors.Count + "\nTotal: " + (doneRooms.Count + doors.Count));

        if (generationMode == GenerationMode.Manual)
            yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Space));
        if (percentageOfRoomsToRemove > 0)
        {
            StartCoroutine(RemoveSmallestRooms());

            while (!removingDone)
            {
                yield return new WaitForSeconds(0.1f);
            }
        }



        AddWalls();

        occupiedDoors = new();

        if (!randomDoorSizes)
        {
            foreach (Door door in doors)
            {
                occupiedDoors.Add(new Vector2Int(door.posX, door.posY));
                
            }
        }

        else
        {
            foreach (Door door in doors)
            {
                

                occupiedDoors.Add(new Vector2Int(door.posX, door.posY));
                
                if (door.doorRect.width > door.doorRect.height)
                {
                    for (int i = 1; i < door.doorRect.width; i++)
                    {
                        occupiedDoors.Add(new Vector2Int(door.posX+i, door.posY));
                        
                    }
                }
                else if (door.doorRect.height > door.doorRect.width)
                {
                    for (int i = 1; i < door.doorRect.height; i++)
                    {
                        occupiedDoors.Add(new Vector2Int(door.posX, door.posY+i));
                        
                    }
                }
            }
        }

        foreach (Room room in doneRooms)
        {
            SpawnWallsForRoom(room);
            if (generationMode != GenerationMode.Instant)
            {
                yield return new WaitForSeconds(0.1f);
            }
        }
        FloodFillFloors();

        SetPlayerStart();

        BakeNavMesh();

    }

    #region Spawning Prefabs

    private void SpawnWall(Vector2Int position, Vector3 offset)
    {
        if (!occupiedWalls.Contains(position) && !occupiedDoors.Contains(position))
        {
            occupiedWalls.Add(position);

            Instantiate(wallPrefab, new Vector3(position.x+offset.x,offset.y,position.y+offset.z), Quaternion.identity).transform.SetParent(wallParent.transform);
        }
    }

    private void SpawnWallsForRoom(Room room)
    {
        for (int x = room.posX; x < room.posX+room.width; x++) 
        {
            //Bottom Walls
            SpawnWall(new Vector2Int(x, room.posY), new Vector3(0.5f, 0.5f, 0.5f));


            //Top Walls
            SpawnWall(new Vector2Int(x, room.posY+room.height-1), new Vector3(0.5f, 0.5f, 0.5f));          
        }

        for (int y = room.posY; y < room.posY + room.height; y++)
        {
            //Left Walls
            SpawnWall(new Vector2Int(room.posX, y), new Vector3(0.5f, 0.5f, 0.5f));
    
            //Right Walls
            SpawnWall(new Vector2Int(room.posX + room.width - 1, y), new Vector3(0.5f, 0.5f, 0.5f));
        }
    }

    /*
    private void SpawnFloorForRoom(Room room)
    {
        for (int x = room.posX+1; x < room.posX+room.width-1;x++)
        {
            for (int y = room.posY + 1; y < room.posY+room.height - 1; y++)
            {
                Instantiate(floorPrefab, new Vector3(x + .5f, 0, y + .5f), floorPrefab.transform.rotation).transform.SetParent(floorParent.transform);
            }
        }
    }
    */

    private void FloodFillFloors()
    {      
        // List of floors to be done;
        Queue<Vector2Int> floorsQueue = new();

        //Get Starting floor
        floorsQueue.Enqueue(new Vector2Int(doneRooms[1].posX + 1, doneRooms[1].posY + 1));

        Vector2Int currentFloor;

        // Only run if the queue is not empty
        while (floorsQueue.TryDequeue(out currentFloor))
        {
            
            // Create floor
            Instantiate(floorPrefab, new Vector3(currentFloor.x + .5f, 0, currentFloor.y + .5f), floorPrefab.transform.rotation).transform.SetParent(floorParent.transform);

            // Get possible neighbours (4 max)
            List<Vector2Int> neighbours = new();

            // Currently checked neighbour
            Vector2Int checking = new Vector2Int(currentFloor.x + 1, currentFloor.y);
            CheckNeighbourFloor( floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x - 1, currentFloor.y);
            CheckNeighbourFloor( floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x, currentFloor.y + 1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x, currentFloor.y - 1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x + 1, currentFloor.y+1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x - 1, currentFloor.y+1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x+1, currentFloor.y - 1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            checking = new Vector2Int(currentFloor.x-1, currentFloor.y - 1);
            CheckNeighbourFloor(floorsQueue, neighbours, checking);

            // Add floor to floorDictionary
            floorDictionary.Add(currentFloor, neighbours);
        }
        
    }

    private void CheckNeighbourFloor(Queue<Vector2Int> toDo, List<Vector2Int> neighbourList, Vector2Int toCheck)
    {
        if (!occupiedWalls.Contains(toCheck))
        {
            neighbourList.Add(toCheck);
            if (!toDo.Contains(toCheck) && !floorDictionary.ContainsKey(toCheck))
            { 
                toDo.Enqueue(toCheck);
            }
        }
    }

    #endregion

    #region Player Movement

    [Button(enabledMode: EButtonEnableMode.Playmode)]
    private void SetPlayerStart()
    {
        SetPlayerStartPosition.Invoke(new Vector3(doneRooms[0].posX + 1.5f, 0.5f, doneRooms[0].posY + 1.5f));
    }

    private void CheckPlayerInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray cameraRay = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(cameraRay, out RaycastHit hitInfo, Mathf.Infinity,layerMask))
            {
                Vector3 clickPosition = hitInfo.point;
                LastClick = cameraRay;
                LastPoint = clickPosition;

                if (pathFindingMode == PathFindingMode.NavMesh)
                OnClick.Invoke(clickPosition);

                if (pathFindingMode == PathFindingMode.BFS)
                BFSPathFinding(clickPosition);
            }
        }

    }

    private void BFSPathFinding(Vector3 moveTo)
    {
        //Get Floor to move to
        Vector2Int destination = new Vector2Int((int)MathF.Floor(moveTo.x), (int)MathF.Floor(moveTo.z));

        //Get Start Point
        Vector2Int start = new Vector2Int((int)MathF.Floor(PlayerController.instance.gameObject.transform.position.x), (int)MathF.Floor(PlayerController.instance.gameObject.transform.position.z));


        //Path Finding
        Dictionary<Vector2Int, Vector2Int> pathData = new();
        Queue<Vector2Int> queue = new();

        //Add start node to queue
        queue.Enqueue(start);

        pathData.Add(start, start);

        Vector2Int currentFloor; 
        while (queue.TryDequeue(out currentFloor)) 
        {
            foreach (Vector2Int neighbour in floorDictionary[currentFloor])
            {
                if (!pathData.ContainsKey(neighbour))
                {
                    pathData.Add(neighbour, currentFloor);
                    queue.Enqueue(neighbour);
                }
            }
        }

        

        PlayerController.instance.MoveOnPath(ReconstructPath(start, destination, pathData));

    }


    private List<Vector2Int> ReconstructPath(Vector2Int start, Vector2Int end, Dictionary<Vector2Int,Vector2Int> data)
    {
        List<Vector2Int> path = new();
        Vector2Int next = end;
        
        while (next != start)
        {
            path.Add(next);
            next = data[next];
        }
        path.Reverse();
        return path;
    }

    [Button(enabledMode: EButtonEnableMode.Playmode)]
    private void BakeNavMesh()
    {
        navSurface.BuildNavMesh();
        Debug.Log("Baking NavMesh");
    }

    


    #endregion


    #region Drawing
    public void DrawRooms()
    {
        foreach (Room room in rooms)
        {
            AlgorithmsUtils.DebugRectInt(room.roomRect, color: Color.yellow);
        }
        foreach (Room room in doneRooms)
        {
            AlgorithmsUtils.DebugRectInt(room.roomRect, color: Color.blue);
        }
        foreach (RectInt wall in walls)
        {
            AlgorithmsUtils.DebugRectInt(wall, color: Color.blue);
        }
        foreach (Door door in doors)
        {
            AlgorithmsUtils.DebugRectInt(door.doorRect, color: Color.cyan);
        }
        if (currentRoom != null)
        AlgorithmsUtils.DebugRectInt(currentRoom.roomRect, color: Color.red);
        
    }
    public void DrawGraph()
    {
        foreach (RectInt node in dungeonGraph.adjacencyList.Keys)
        {
            foreach (RectInt connection in dungeonGraph.adjacencyList[node])
            {
                Debug.DrawLine(new Vector3(node.center.x,0,node.center.y), new Vector3(connection.center.x, 0, connection.center.y), color: Color.magenta);
            }
        }
        if (currentEdge[0] != null)
        {
            Debug.DrawLine(new Vector3(currentEdge[0].center.x, 0, currentEdge[0].center.y), new Vector3(currentEdge[1].center.x, 0, currentEdge[1].center.y), color: Color.red);
        }
    }
    #endregion
}
