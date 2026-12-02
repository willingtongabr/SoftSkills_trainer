using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Permite girar a câmera com o botão direito do mouse para testar no Editor.
// No celular este script não faz nada (a cabeça é controlada pelo TrackedPoseDriver).
public class EditorCameraLook : MonoBehaviour
{
    [Header("Sensibilidade do Mouse")]
    public float sensibilidade = 0.1f;

#if UNITY_EDITOR
    private float rotationX = 0f;
    private float rotationY = 0f;

    void Start()
    {
        Vector3 currentRot = transform.localRotation.eulerAngles;
        rotationX = currentRot.y;
        rotationY = currentRot.x > 180f ? currentRot.x - 360f : currentRot.x;
    }

    void LateUpdate()
    {
        bool carregandoBotaoDireito = false;
        Vector2 mouseDelta = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            carregandoBotaoDireito = Mouse.current.rightButton.isPressed;
            mouseDelta = Mouse.current.delta.ReadValue();
        }
#else
        carregandoBotaoDireito = Input.GetMouseButton(1);
        mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif

        if (carregandoBotaoDireito)
        {
            rotationX += mouseDelta.x * sensibilidade;
            rotationY -= mouseDelta.y * sensibilidade;
            rotationY = Mathf.Clamp(rotationY, -89f, 89f);
            transform.localRotation = Quaternion.Euler(rotationY, rotationX, 0f);
        }
    }
#endif
}
