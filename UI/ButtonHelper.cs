using R3;
using System;
using R3.Triggers;
using UnityEngine;
using TriInspector;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Helpers.UI
{
[AddComponentMenu("UI (Canvas)/Helpers/Button Helper")]
[RequireComponent(typeof(Button))]
public class ButtonHelper : MonoBehaviour
{
    [field: SerializeField, ReadOnly] public Button Btn { get; private set; }
    [field: SerializeField, ReadOnly] public RectTransform RT { get; private set; }

    public Observable<Unit> OnPointerDown => _pointerDown;
    public Observable<Unit> OnPointerUp => _pointerUp;

    readonly Subject<Unit> _pointerDown = new();
    readonly Subject<Unit> _pointerUp = new();

    protected void OnValidate()
    {
        Btn ??= GetComponent<Button>();
        RT ??= GetComponent<RectTransform>();
    }

    [ContextMenu("Init")]
    public virtual void Init()
    {
        Btn.OnPointerDownAsObservable()
           .Subscribe(OnPointerDown_raise)
           .AddTo(this);

        Btn.OnPointerUpAsObservable()
           .Subscribe(OnPointerUp_raise)
           .AddTo(this);
    }

    void OnPointerDown_raise(PointerEventData _)
    {
        if(!IsInteractable()) return;

        _pointerDown.OnNext(Unit.Default);
    }

    void OnPointerUp_raise(PointerEventData _)
    {
        if(!IsInteractable()) return;

        _pointerUp.OnNext(Unit.Default);
    }

    bool IsInteractable() => Btn.interactable;
}
}
