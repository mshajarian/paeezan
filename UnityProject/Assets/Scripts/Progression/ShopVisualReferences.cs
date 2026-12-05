using System;
using UnityEngine;

namespace Progression
{
    [CreateAssetMenu(menuName = "Progression/Shop Visual References")]
    public sealed class ShopVisualReferences : ScriptableObject
    {
        [SerializeField] private Entry[] entries;

        public Sprite Find(string id)
        {
            if (entries == null)
                return null;

            foreach (var entry in entries)
            {
                if (entry.id == id)
                    return entry.sprite;
            }

            return null;
        }

        [Serializable]
        private struct Entry
        {
            public string id;
            public Sprite sprite;
        }
    }
}
