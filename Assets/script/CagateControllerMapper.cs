using UnityEngine;
using UnityEngine.InputSystem;

public sealed class CagateControllerMapper : MonoBehaviour
{
    [SerializeField] private CagateControlClient client;

    [Header("Bindings")]
    [SerializeField] private InputActionReference startAction;
    [SerializeField] private InputActionReference autoStartAction;
    [SerializeField] private InputActionReference cashOutAction;

    [Header("Slot keys mapping")]
    [SerializeField] private int startKey = 0;
    [SerializeField] private int autoStartKey = 1;
    [SerializeField] private int cashOutKey = 4;

    private void OnEnable()
    {
        Bind(startAction, startKey);
        Bind(autoStartAction, autoStartKey);
        Bind(cashOutAction, cashOutKey);
    }

    private void OnDisable()
    {
        Unbind(startAction);
        Unbind(autoStartAction);
        Unbind(cashOutAction);
    }

    private void Bind(InputActionReference actionRef, int key)
    {
        if (client == null)
            return;

        if (actionRef == null || actionRef.action == null)
            return; 

        var action = actionRef.action;
        action.Enable();

        action.started += OnStarted;
        action.canceled += OnCanceled;

        void OnStarted(InputAction.CallbackContext _)
        {
            client.EnqueueSetButton(key, 1);
        }

        void OnCanceled(InputAction.CallbackContext _)
        {
            client.EnqueueSetButton(key, 0);
        }
    }

    private void Unbind(InputActionReference actionRef)
    {
        if (actionRef == null || actionRef.action == null) return;

        var action = actionRef.action;

        action.started -= Dummy;
        action.canceled -= Dummy;

        action.Disable();

        static void Dummy(InputAction.CallbackContext _) { }
    }
}
