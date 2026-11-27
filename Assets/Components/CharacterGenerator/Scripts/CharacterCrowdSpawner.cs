using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Test helper: places a grid of generated characters around this object, facing +Z.
    /// R rolls a new crowd. The seed of each character is shown in its name, so a nice
    /// one can be reproduced later.
    /// </summary>
    public class CharacterCrowdSpawner : MonoBehaviour
    {
        [SerializeField]
        CharacterPartCatalog m_Catalog;

        [SerializeField]
        [Min(1)]
        int m_Columns = 6;

        [SerializeField]
        [Min(1)]
        int m_Rows = 3;

        [SerializeField]
        Vector2 m_Spacing = new(1.6f, 2.2f);

        [Tooltip("Seed of the first crowd. 0 = random.")]
        [SerializeField]
        int m_Seed;

        readonly List<GameObject> m_Spawned = new();

        void Start() => Spawn(m_Seed != 0 ? m_Seed : Random.Range(1, int.MaxValue));

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                Spawn(Random.Range(1, int.MaxValue));
        }

        [ContextMenu("Spawn New Crowd")]
        void SpawnNewCrowd() => Spawn(Random.Range(1, int.MaxValue));

        public void Spawn(int seed)
        {
            foreach (GameObject spawned in m_Spawned)
                Destroy(spawned);
            m_Spawned.Clear();

            var random = new System.Random(seed);
            Vector3 origin = new(-(m_Columns - 1) * m_Spacing.x * 0.5f, 0f, 0f);
            for (int row = 0; row < m_Rows; row++)
            {
                for (int column = 0; column < m_Columns; column++)
                {
                    int characterSeed = random.Next();
                    var go = new GameObject($"Character {characterSeed}");
                    go.transform.SetParent(transform, false);
                    // Rows go back and get a half-step shift, so the faces behind stay visible.
                    float shift = row % 2 == 1 ? m_Spacing.x * 0.5f : 0f;
                    go.transform.localPosition = origin + new Vector3(column * m_Spacing.x + shift, 0f, -row * m_Spacing.y);

                    go.AddComponent<CharacterAppearance>().Initialize(m_Catalog, characterSeed);
                    m_Spawned.Add(go);
                }
            }
            Debug.Log($"[{nameof(CharacterCrowdSpawner)}] Crowd seed {seed}");
        }
    }
}
