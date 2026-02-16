using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

public class DungeonGenerator : MonoBehaviour
{
    [Serializable] public class Room
    {
        public int width;
        public int height;
        public int posX;
        public int posY;
        public RectInt roomRect;
    
        public Room(int pWidth, int pHeight, int pPosX, int pPosY)
        {
            width = pWidth;
            height = pHeight;

            posX = pPosX; 
            posY = pPosY;

            roomRect = new RectInt(pPosX, pPosY, pWidth, pHeight);
        }
    }
    
    
    public Room startRoom;
    public List<Room> rooms = new List<Room>();
    public List<Room> doneRooms = new List<Room>();

    private bool splitHorizontally;

    public int minimumRoomSize;
    public int maximumRooms;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        startRoom = new Room(100, 50, 0, 0);        
        rooms.Add(startRoom);
    }
    public void CheckRooms(Room roomA, Room roomB)
    {
        if (roomA.width >= minimumRoomSize * 2 || roomA.height >= minimumRoomSize * 2)
        {
            rooms.Add(roomA);
        }
        else
        {
            doneRooms.Add(roomA);
        }
        if (roomB.width >= minimumRoomSize * 2 || roomB.height >= minimumRoomSize * 2)
        {
            rooms.Add(roomB);
        }
        else
        {
            doneRooms.Add(roomB);
        }
    }
    public void BifurcateVertical(Room room)
    {
        int splitPoint = UnityEngine.Random.Range(minimumRoomSize, room.width + 1 - minimumRoomSize);

        Room roomA = new Room(splitPoint + 1, room.height, room.posX, room.posY);
        Room roomB = new Room(room.width - splitPoint, room.height, room.posX + splitPoint, room.posY);

        CheckRooms(roomA, roomB);
        
        rooms.Remove(room);

    }
    public void BifurcateHorizontal(Room room)
    {
        int splitPoint = UnityEngine.Random.Range(minimumRoomSize, room.height + 1 - minimumRoomSize);

        Room roomA = new Room(room.width, splitPoint + 1, room.posX, room.posY);
        Room roomB = new Room(room.width, room.height - splitPoint, room.posX, room.posY + splitPoint);

        CheckRooms(roomA, roomB);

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

    // Update is called once per frame
    void Update()
    {
        DrawRooms();


        if (Input.GetKeyDown(KeyCode.Space))
        {
            StartCoroutine(GenerateDungeon());    
        }

    }

    IEnumerator GenerateDungeon()
    {
        while (rooms.Count > 0 && doneRooms.Count + rooms.Count < maximumRooms)
        {
            SplitRoom();
            yield return new WaitForSeconds(0.1f);
        }
        
        Debug.Log("all rooms done");
    }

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
    }
}
