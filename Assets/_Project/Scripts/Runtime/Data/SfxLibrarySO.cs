using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Data
{
    [CreateAssetMenu(fileName = "SO_SfxLibrary", menuName = "Goblin Revenge/Audio/Sfx Library")]
    public class SfxLibrarySO : ScriptableObject
    {
        public List<AudioClip> Clips = new List<AudioClip>();

        private Dictionary<string, AudioClip> lookup;

        public bool TryGet(string id, out AudioClip clip)
        {
            clip = null;
            if (string.IsNullOrEmpty(id) || Clips == null)
            {
                return false;
            }

            if (lookup == null)
            {
                lookup = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
                for (int i = 0; i < Clips.Count; i++)
                {
                    if (Clips[i] != null)
                    {
                        lookup[Clips[i].name] = Clips[i];
                    }
                }
            }

            return lookup.TryGetValue(id, out clip) && clip != null;
        }

        private void OnEnable()
        {
            lookup = null;
        }

        private void OnValidate()
        {
            lookup = null;
        }
    }
}
