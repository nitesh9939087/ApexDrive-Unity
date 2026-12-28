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

        [Header("Closed cars, in the order of Cars.cs without the Formula car")]
        public RacerShapes[] racers; public Material racer;

        [Header("Palms with real leaves")]
        public Mesh[] palms; public Material palm;

        [Header("Effects")]
        public Material smoke, glow, ghost, skid; public Shader film;

        [Header("Letters")]
        public Font text, bold, title;

        [Header("Sounds")]
        public AudioClip[] engineOn; public AudioClip[] engineOff; public AudioClip[] engines;   // engines: those of the closed cars, engine_KIND_on_TURNS (Tools/audio/engines.py)
        public AudioClip[] sounds;

        public AudioClip Sound(string name) { foreach (var s in sounds) if (s && s.name == name) return s; return null; }
    }
}
