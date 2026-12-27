using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Everything the game needs at run time. The editor script Builder fills it.</summary>
    public sealed class GameAssets : ScriptableObject
    {
        [Header("Circuit and light")]
        public TextAsset circuit, skies, lane, plants;
        [Tooltip("Golden sunset, night race, rain, sunrise, clear day")] public Texture2D[] skyPictures;
        public Material sky, side, town, road, far;

        [Header("Player's car")]
        public Mesh body; public Mesh glass, shadow, wheelFront, wheelRear, fineBody, fineWheelFront, fineWheelRear;
        public Material carBody, carWheel, carBodyClose, carWheelClose, carGlass, shade;
        public Texture2D[] skins;

        [Header("The others")]
        public Mesh[] rivals; public Material rival;

        [Header("Palms with real leaves")]
        public Mesh[] palms; public Material palm;

        [Header("Free city")]
        public TextAsset city, citySeen; public Material cityHouse, cityGround, cityThing, cityLeaf, beacon, thing; public Mesh[] cityThings; public Mesh roadBody, roadBodyFar, roadWheel; public Mesh[] traffic, trafficFar, street, people; public Material person, roadCar; public Texture2D cityMap;

        [Header("Effects")]
        public Material smoke, glow, ghost, skid; public Shader film;

        [Header("Letters")]
        public Font text, bold, title;

        [Header("Sounds")]
        public AudioClip[] engineOn; public AudioClip[] engineOff;
        public AudioClip[] sounds;

        public AudioClip Sound(string name) { foreach (var s in sounds) if (s && s.name == name) return s; return null; }
    }
}
