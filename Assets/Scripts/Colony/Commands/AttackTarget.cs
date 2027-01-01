using System.Collections.Generic;
using UnityEngine;

// Тот, на кого можно приказать напасть
public abstract class AttackTarget : MonoBehaviour {
    public static IReadOnlyList<AttackTarget> All => ActiveObjects<AttackTarget>.All;

    public Vector3 Position => transform.position;

    // Урон считает хост
    public abstract void TakeDamage(int damage, AI.Settler attacker);

    protected virtual void OnEnable() {
        ActiveObjects<AttackTarget>.Add(this);
    }

    protected virtual void OnDisable() {
        ActiveObjects<AttackTarget>.Remove(this);
    }
}
