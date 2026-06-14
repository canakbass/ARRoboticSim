using UnityEngine;

/// <summary>
/// Robot uzuvlarındaki çarpışmaları algılar ve ana denetleyiciye (RobotController) acil durdurma (E-Stop) sinyali gönderir.
/// </summary>
public class RobotCollisionDetector : MonoBehaviour
{
    public RobotController mainController;

    private void OnCollisionEnter(Collision collision)
    {
        // Kullanıcı isteği üzerine tamamen iptal edildi
    }

    private void OnTriggerEnter(Collider other)
    {
        // Kullanıcı isteği üzerine tamamen iptal edildi
    }

    private void FixedUpdate()
    {
        // Kullanıcı isteği üzerine tamamen iptal edildi
    }

    private void CheckHit(Collider hit)
    {
        // Kullanıcı isteği üzerine tamamen iptal edildi
    }

}
