using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class RandomDecorObject : MonoBehaviour {
    [Serializable]
    public class PerlinGroup {
        public float key;

        [Range(0f, 1f)]
        public float density = 1f;

        public Sprite[] sprites;
    }

    [SerializeField]
    private List<PerlinGroup> _groups;

    [SerializeField]
    private SpriteRenderer _spriteRenderer;

    public void Init(float seed) {
        int combinedSeed = Mathf.FloorToInt(seed * 10000) + transform.GetEntityId().GetHashCode();
        Sprite sprite = PickSprite(transform.position, seed, new System.Random(combinedSeed));
        if (sprite == null) {
            Destroy(gameObject);
            return;
        }

        _spriteRenderer.sprite = sprite;
    }

    // null — в этом месте пусто
    public Sprite PickSprite(Vector2 position, float seed, System.Random random) {
        float value = Mathf.PerlinNoise((position.x + seed) / 10f, (position.y + seed) / 10f);
        PerlinGroup group = _groups.OrderBy(g => Mathf.Abs(g.key - value)).FirstOrDefault();
        if (group?.sprites == null || group.sprites.Length == 0 || random.NextDouble() > group.density) {
            return null;
        }

        return group.sprites[random.Next(group.sprites.Length)];
    }
}
