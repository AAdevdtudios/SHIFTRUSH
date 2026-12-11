using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// The garage's rooms (the daylight Workshop, the Night Garage, any more you build later). Only one stands at a
    /// time. The player picks it in the garage (ROOM tabs) and it's remembered. Each room carries its own StudioSet,
    /// so its lighting comes and goes with it. Add a room: build it under the Showroom, add a row here.
    /// </summary>
    public class GarageRooms : MonoBehaviour
    {
        [System.Serializable]
        public class Room
        {
            public string name = "WORKSHOP";
            public GameObject set;
        }

        public Room[] rooms = new Room[0];
        [Tooltip("The room a new player starts in.")]
        public int startRoom = 0;

        const string Key = "GripPro.GarageRoom";
        int current = -1;

        public static GarageRooms Instance { get; private set; }
        public int Current { get { return current; } }
        public static event System.Action Changed;

        void Awake()
        {
            Instance = this;
            Apply(PlayerPrefs.GetInt(Key, startRoom));
        }

        void Start() { Apply(current); } // after the menu's first screen has shown its set

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>False for a room that isn't the chosen one, so screens that show the set never wake it.</summary>
        public static bool Allows(GameObject g)
        {
            var i = Instance;
            if (i == null || i.current < 0) return true;
            for (int k = 0; k < i.rooms.Length; k++)
                if (i.rooms[k].set == g) return k == i.current;
            return true;
        }

        public void Choose(int index)
        {
            Apply(index);
            PlayerPrefs.SetInt(Key, current);
            PlayerPrefs.Save();
        }

        void Apply(int index)
        {
            if (rooms.Length == 0) return;
            current = Mathf.Clamp(index, 0, rooms.Length - 1);
            // Old room off first, so its lighting hands back before the new one takes over.
            for (int k = 0; k < rooms.Length; k++)
                if (k != current && rooms[k].set != null) rooms[k].set.SetActive(false);
            if (rooms[current].set != null) rooms[current].set.SetActive(true);
            Changed?.Invoke();
        }
    }
}
