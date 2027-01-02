using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>What belongs to one circuit: its numbers, the map of the road for the shaders, colours of its plants and places of its palms, and what stands beside the road for mirrors.</summary>
    [Serializable] public sealed class TrackAssets { public string id; public TextAsset circuit, lane, plants; public Texture photo; public Texture2D around; }

    /// <summary>Everything the game needs at run time. The editor script Builder fills it.</summary>
    public sealed class GameAssets : ScriptableObject
    {
        [Header("Circuit and light")]
        [Tooltip("The circuits, in the order of Tracks.cs")] public TrackAssets[] tracks;
        public TextAsset circuit, skies;   // circuit: that of the first track, the one of the online races
        [Tooltip("Golden sunset, night race, rain, sunrise, clear day")] public Texture2D[] skyPictures;
        public Material sky, side, town, road, far;

        [Header("Player's car")]
        public Mesh body; public Mesh glass, shadow, wheelFront, wheelRear, fineBody, fineWheelFront, fineWheelRear;
        public Material carBody, carWheel, carBodyClose, carWheelClose, carGlass, window, under, shade;
        public Texture2D[] skins;

        [Header("The others")]
        public Mesh[] rivals; public Material rival; public Texture rivalsOwn;   // the same cars in the paints that one can choose (Tools/ownpaint.py)

        [Header("Closed cars, in the order of Cars.cs without the Formula car")]
        public RacerShapes[] racers; public Material racer;

        [Header("Vehicles of the work, and the same for the traffic: Livery.apx")]
        public WorkShapes[] works; public Material livery;

        [Header("Endless road")]
        public Material marks; public Material ground, highway, plants, sea, tunnel, traffic, neon; [Tooltip("Trucks, vans and buses: Traffic.apx")] public Mesh[] rides; public Texture endless;   // endless: the picture on the first page

        [Header("Open world")]
        public TextAsset open; public Material print; public Texture openMap, openCard, openCars;   // openMap: the world seen from above; openCard: the picture on the first page; openCars: all cars, five in a row (Tools/open)
        [Tooltip("The people of the town: shapes and movements, and a picture for each of them")] public TextAsset people; public Material person; public Texture[] clothes;

        [Header("Palms with real leaves")]
        public Mesh[] palms; public Material palm;

        [Header("Effects")]
        public Material smoke, glow, ghost, skid; public Shader film;

        [Header("Letters")]
        public Font text, bold, title;

        [Header("Sounds")]
        public AudioClip[] engineOn; public AudioClip[] engineOff; public AudioClip[] engines;   // engines: those of the closed cars, engine_KIND_on_TURNS (Tools/audio/engines.py)
        public AudioClip[] sounds;

        /// <summary>The shapes of a dressed vehicle: cab, patrol, medic, citybus, hauler, parcel. null: there is none of this name.</summary>
        public WorkShapes Work(string id) { if (works != null) foreach (var w in works) if (w.id == id) return w; return null; }

        public AudioClip Sound(string name) { foreach (var s in sounds) if (s && s.name == name) return s; return null; }
    }
}
