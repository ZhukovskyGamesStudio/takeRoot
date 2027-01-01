using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CursorManager : MonoBehaviour {
    public static CursorManager Instance;

    [SerializeField]
    private Texture2D _search, _move, _attack;

    [SerializeField]
    private Texture2D _destroy, _water, _transport, _cancel, _explore;

    [SerializeField]
    private Texture2D _undecidedCursor, _roboCursor, _plantsCursor;

    [SerializeField]
    private List<Texture2D> _wakeupAnimation;

    private Coroutine _cursorAnimation;
    private Texture2D _normal;
    private CursorType _current = CursorType.Normal;

    private void Awake() {
        if (Instance != null) {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SetCursorByRace(Race race) {
        Texture2D raceCursor = race switch {
            Race.None => _undecidedCursor,
            Race.Robots => _roboCursor,
            _ => _plantsCursor
        };

        // Вызывается каждый кадр из PlayerCursor: не перебиваем курсор выбранного инструмента
        if (_normal == raceCursor) {
            return;
        }

        _normal = raceCursor;
        if (_current == CursorType.Normal) {
            ChangeCursor(CursorType.Normal);
        }
    }

    public static void ChangeCursor(CursorType type) {
        if (Instance == null) {
            return;
        }

        Instance.StopAnimation();
        Instance._current = type;
        Vector2 hotspot = Vector2.zero;
        Texture2D newTexture;
        if (type == CursorType.Wakeup) {
            Instance.StartAnimation();
            return;
        }

        switch (type) {
            case CursorType.Normal:
                newTexture = Instance._normal;
                break;
            case CursorType.Search:
                newTexture = Instance._search;
                hotspot = new Vector2(20, 11);
                break;
            case CursorType.TacticalMove:
                newTexture = Instance._move;
                break;
            case CursorType.TacticalAttack:
                newTexture = Instance._attack;
                break;
            case CursorType.Destroy:
                newTexture = Instance._destroy;
                hotspot = new Vector2(6, 6);
                break;
            case CursorType.Water:
                newTexture = Instance._water;
                hotspot = new Vector2(8, 1);
                break;
            case CursorType.Transport:
                newTexture = Instance._transport;
                hotspot = new Vector2(16, 16);
                break;
            case CursorType.Cancel:
                newTexture = Instance._cancel;
                hotspot = Vector2.one * 16;
                break;
            case CursorType.Explore:
                newTexture = Instance._explore;
                hotspot = new Vector2(9, 28);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }

        Cursor.SetCursor(newTexture, hotspot, CursorMode.Auto);
    }

    private void StartAnimation() {
        _cursorAnimation = StartCoroutine(CursorAnimation(_wakeupAnimation, Vector2.one * 5, 0.25f));
    }

    private IEnumerator CursorAnimation(List<Texture2D> textures, Vector2 shift, float delay) {
        int cur = 0;
        while (true) {
            Cursor.SetCursor(textures[cur], shift, CursorMode.Auto);
            cur++;
            cur %= textures.Count;
            yield return new WaitForSeconds(delay);
        }
    }

    private void StopAnimation() {
        if (_cursorAnimation != null) {
            StopCoroutine(_cursorAnimation);
        }
    }
}

public enum CursorType {
    Normal,
    Search,
    Wakeup,
    TacticalMove,
    TacticalAttack,
    Destroy,
    Water,
    Transport,
    Cancel,
    Explore
}