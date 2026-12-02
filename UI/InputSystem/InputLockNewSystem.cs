using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace Helpers
{
/// <summary>
/// Input System version of <see cref="InputLock"/>: locks are counted per action map.
/// First lock disables the map, last unlock restores its wanted state.
/// <see cref="Lock()"/> locks all maps, <see cref="Lock(InputActionMap)"/> - one map.
/// <see cref="SetEnabled"/> is the only way to turn a map on or off: under a lock it only changes the wanted state.
/// UI is locked too only if the UI input module uses the same <see cref="InputActionAsset"/>.
/// </summary>
public class InputLockNewSystem : IInputLock
{
#region Fields

    public event Action<bool> OnToggleInputLock;
    public bool IsLocked => _lockCount > 0;

    int _lockCount;
    readonly InputActionAsset _actions;
    readonly Dictionary<InputActionMap, MapLock> _mapLocks = new();
    readonly List<RaycastResult> _raycastResults = new(4);

#endregion

#region Public methods

    public InputLockNewSystem(InputActionAsset actions) => _actions = actions;

    public IDisposable Lock()
    {
        foreach (var map in _actions.actionMaps)
            LockMap(map);

        if (_lockCount++ == 0)
            OnToggleInputLock?.Invoke(true);

        return new Handle(UnlockAll);
    }

    public IDisposable Lock(InputActionMap map)
    {
        LockMap(map);
        return new Handle(() => UnlockMap(map));
    }

    public void SetEnabled(InputActionMap map, bool enabled)
    {
        if (_mapLocks.TryGetValue(map, out var mapLock))
        {
            mapLock.IsWanted = enabled;
            _mapLocks[map] = mapLock;
            return;
        }

        if (enabled)
            map.Enable();
        else
            map.Disable();
    }

    public bool IsPointerOverUI(Vector2 touchPos, GameObject targetGO)
    {
        _raycastResults.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) {position = touchPos}, _raycastResults);

        return _raycastResults.Count > 0 && _raycastResults[0].gameObject != targetGO;
    }

#endregion

#region Private methods

    void UnlockAll()
    {
        foreach (var map in _actions.actionMaps)
            UnlockMap(map);

        if (--_lockCount == 0)
            OnToggleInputLock?.Invoke(false);
    }

    void LockMap(InputActionMap map)
    {
        _mapLocks.TryGetValue(map, out var mapLock);

        if (mapLock.Count == 0)
        {
            mapLock.IsWanted = map.enabled;
            map.Disable();
        }

        mapLock.Count++;
        _mapLocks[map] = mapLock;
    }

    void UnlockMap(InputActionMap map)
    {
        var mapLock = _mapLocks[map];

        if (--mapLock.Count > 0)
        {
            _mapLocks[map] = mapLock;
            return;
        }

        _mapLocks.Remove(map);
        if (mapLock.IsWanted)
            map.Enable();
    }

#endregion

#region Data

    struct MapLock
    {
        public int Count;
        public bool IsWanted;
    }

    class Handle : IDisposable
    {
        Action _unlock;

        public Handle(Action unlock) => _unlock = unlock;

        // Second Dispose does nothing, so one handle can't unlock someone else's lock
        public void Dispose()
        {
            _unlock?.Invoke();
            _unlock = null;
        }
    }

#endregion
}
}
