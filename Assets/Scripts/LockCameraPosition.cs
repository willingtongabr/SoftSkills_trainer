using UnityEngine;

public class LockCameraPosition : MonoBehaviour
{
    private Vector3 targetPosition = Vector3.zero; // Como é filha, a posição local ideal é (0,0,0)

    void LateUpdate()
    {
        // Garante que a câmara se mantém no centro exato do objeto pai (PontoDeSpawnCamara)
        transform.localPosition = targetPosition;
    }
}//-0.60 1.5 -0,1