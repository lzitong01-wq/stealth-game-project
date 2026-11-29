using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    [Serializable]
    public class EnemyLibraryEntry
    {
        public int typeId;
        public EnemyProfile profile;
        public GameObject prefab;
    }

    [CreateAssetMenu(menuName = "Stealth/Enemy Library", fileName = "EnemyLibrary")]
    public class EnemyLibrary : ScriptableObject
    {
        public List<EnemyLibraryEntry> entries = new List<EnemyLibraryEntry>();

        public EnemyLibraryEntry Find(int typeId)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                EnemyLibraryEntry entry = entries[i];
                if (entry != null && entry.typeId == typeId)
                    return entry;
            }

            return null;
        }

        public EnemyProfile ProfileFor(int typeId)
        {
            EnemyLibraryEntry entry = Find(typeId);
            return entry != null ? entry.profile : null;
        }

        public GameObject PrefabFor(int typeId)
        {
            EnemyLibraryEntry entry = Find(typeId);
            return entry != null ? entry.prefab : null;
        }
    }
}
