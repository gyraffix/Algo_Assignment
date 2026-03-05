using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using static DungeonGenerator;
using NaughtyAttributes;
using TMPro;

public class Graph<T>
{
    public Dictionary<T, List<T>> adjacencyList;


    public Graph()
    {
        adjacencyList = new Dictionary<T, List<T>>();
    }

    public void AddNode(T node)
    {
        if (!adjacencyList.ContainsKey(node))
            adjacencyList.Add(node, new List<T>());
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
}


public class DungeonGenerator : MonoBehaviour
{
    #region Room and Door Definitions
    public class Room
    {
        public int width;
        public int height;
        public int posX;
        public int posY;
        public RectInt roomRect;
        public List<Door> doors;
        public List<Room> connectedRooms;

        public Room(int pWidth, int pHeight, int pPosX, int pPosY)
        {
            width = pWidth;
            height = pHeight;

            posX = pPosX; 
            posY = pPosY;

            roomRect = new RectInt(pPosX, pPosY, pWidth, pHeight);
            doors = new List<Door>();     
            connectedRooms = new List<Room>();
        }
    }

    public class Door
    {
        public int posX;
        public int posY;
        public Room roomA;
        public Room roomB;
        public RectInt doorRect;

        public Door(int posX, int posY, Room roomA, Room roomB)
        {
            this.posX = posX;
            this.posY = posY;
            this.roomA = roomA;
            this.roomB = roomB;

            doorRect = new RectInt(posX,posY,1,1);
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
    private enum GenerationMode {Instant, Automatic, Manual};
    [SerializeField] private GenerationMode generationMode;

    public Vector2Int StartingRoomSize;
    public Room startRoom;
    private RectInt startRoomWalls;

    private Room currentRoom;
    public List<Room> rooms = new List<Room>();
    public List<Room> doneRooms = new List<Room>();

    private bool splitHorizontally;

    public int minimumRoomSize;
    public int maximumRooms;

    private List<Door> doors = new List<Door>();
    public bool randomDoorSizes;

    private Graph<RectInt> dungeonGraph;
    
    #endregion

    #region Start and Restart
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        startRoom = new Room(StartingRoomSize.x, StartingRoomSize.y, 0, 0);
        startRoomWalls = new RectInt(-1, -1, StartingRoomSize.x + 2, StartingRoomSize.y + 2);
        rooms.Add(startRoom);
        dungeonGraph = new();
        StopAllCoroutines();
        StartCoroutine(GenerateDungeon());
    }

    [Button(enabledMode: EButtonEnableMode.Playmode)]
    public void RemakeDungeon()
    {
        StopAllCoroutines();
        doors.Clear();
        doneRooms.Clear();
        rooms.Clear();
        currentRoom = null;
        startRoom = new Room(StartingRoomSize.x, StartingRoomSize.y, 0, 0);
        startRoomWalls = new RectInt(-1, -1, StartingRoomSize.x + 2, StartingRoomSize.y + 2);
        rooms.Add(startRoom);
        dungeonGraph = new();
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
    }

    #endregion


    // Update is called once per frame
    void Update()
    {
        DrawRooms();
        DrawGraph();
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
    }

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
        foreach(Door door in doors)
        {
            AlgorithmsUtils.DebugRectInt(door.doorRect, color: Color.cyan);
        }
        if (currentRoom != null)
        AlgorithmsUtils.DebugRectInt(currentRoom.roomRect, color: Color.red);
        AlgorithmsUtils.DebugRectInt(startRoomWalls, color: Color.blue);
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
    }
    #endregion
}
