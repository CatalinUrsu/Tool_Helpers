using System;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace Helpers
{
/// <summary>
/// Locks UI and physics clicks by disabling the EventSystem input module. Works with any input backend.
/// For the Input System package use <c>InputLockNewSystem</c>: it also locks gameplay action maps.
/// </summary>
public class InputLock : IInputLock
{
#region Fields

    public event Action<bool> OnToggleInputLock;
    public bool IsLocked => _lockCount > 0;

    int _lockCount;
    readonly BaseInputModule _module;
    readonly List<RaycastResult> _raycastResults = new(4);

#endregion

#region Public methods

    // Module is kept here: EventSystem.currentInputModule can be null while the module is disabled
    public InputLock(BaseInputModule module) => _module = module;

    public IDisposable Lock()
    {
        if (_lockCount++ == 0)
            SetLocked(true);

        return new Handle(Unlock);
    }

    // While locked there is no blocker canvas to hit, so world clicks must still see "over UI"
    public bool IsPointerOverUI(Vector2 touchPos, GameObject targetGO)
    {
        if (IsLocked) return true;

        _raycastResults.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) {position = touchPos}, _raycastResults);

        return _raycastResults.Count > 0 && _raycastResults[0].gameObject != targetGO;
    }

#endregion

#region Private methods

    void Unlock()
    {
        if (--_lockCount == 0)
            SetLocked(false);
    }

    void SetLocked(bool locked)
    {
        _module.enabled = !locked;
        OnToggleInputLock?.Invoke(locked);
    }

#endregion

#region Data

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
