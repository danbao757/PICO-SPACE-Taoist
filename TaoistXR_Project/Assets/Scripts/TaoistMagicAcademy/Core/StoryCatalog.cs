using System;
using UnityEngine;
using UnityEngine.Video;

namespace TaoistMagicAcademy.Core
{
    // Built by Tools/prepare_story.py. Real asset references keep clips in Android builds.
    public sealed class StoryCatalog : ScriptableObject
    {
        [Serializable]
        public struct Shot
        {
            public string id;
            public VideoClip clip;
            public Texture2D tail;
            public Texture2D poster;
        }

        public Shot[] shots;
        public Texture2D[] reportCards;
        public Material unlit;
        public Shader transition;

        public Shot Find(string id)
        {
            foreach (var shot in shots)
                if (shot.id == id) return shot;
            return default;
        }
    }
}
