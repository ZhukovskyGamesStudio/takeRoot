using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using GameResources;
using Survival;
using Unity.Netcode;

public class Health : NetworkBehaviour {
    [Header("Health Settings")]
    public float maxHealth = 100f;

    [HideInInspector]
    public float currentHealth;

    private IResourceManager _resources;

    [SerializeField]
    private List<ResourcesData> _drop;

    private GridObject _grid;
    public event Action OnDeath;
    public event Action<float> OnHealthChanged;

    public bool IsDead => currentHealth <= 0f;

    private void Start() {
        currentHealth = maxHealth;
        _resources = ServiceLocator.Container.Single<IResourceManager>();
        _grid = GetComponent<GridObject>();
    }

    public void TakeDamage(float damage) {
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        OnHealthChanged?.Invoke(currentHealth);
        SyncHealthClientRpc(currentHealth);
    }

    [ClientRpc]
    private void SyncHealthClientRpc(float health) {
        if (!IsHost) {
            currentHealth = health;
            OnHealthChanged?.Invoke(health);
        }
    }

    // Сам предмет у второго игрока убирает сеть, здесь только то, что меняется вокруг него
    [ClientRpc]
    private void DieClientRpc() {
        if (!IsHost) {
            OnDeath?.Invoke();
        }
    }

    // Второй игрок вернулся посреди партии: начатое ломать видно и у него
    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<Health>("health of things", h => h._grid != null && h.currentHealth < h.maxHealth, (writer, health) => writer.Write(health.currentHealth), (reader, health) => {
            health.currentHealth = reader.ReadSingle();
            if (health.TryGetComponent(out BreakableDoor door)) {
                door.ShowCracks(health.currentHealth);
            }
        });
    }

    public void Die() {
        OnDeath?.Invoke();
        DieClientRpc();
        _grid.FreeTiles();
        ServiceLocator.Container.Single<IFilthService>()?.AddLitter(_grid.GetObjectPositions().Select(c => Vector2Int.RoundToInt(c)));
        if (TryGetComponent(out BreakableDoor door)) {
            door.Break();
        } else if (TryGetComponent(out LootContainer _)) {
            ServiceLocator.Container.Single<ILootService>().Dismantle(_grid, GetComponent<CommandTarget>().Data.AssignedSettler);
        } else {
            foreach (ResourcesData drop in _drop) {
                _resources.SpawnResource(transform.position, drop.type, drop.amount);
            }
        }

        GetComponent<NetworkObject>().Despawn(false);
    }

    public override void OnNetworkDespawn() {
         Destroy(gameObject);
    }
}