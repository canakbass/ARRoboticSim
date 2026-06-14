using UnityEngine;
#if UNITY_XR_ARFOUNDATION
using UnityEngine.XR.ARFoundation;
#endif

/// <summary>
/// AR zeminlerine (Masa, zemin, duvar) otomatik olarak fiziksel çarpışma kutusu (MeshCollider) ekler.
/// Böylece havadan bırakılan nesneler masada seker veya durur, sonsuzluğa düşmez.
/// 
/// KURULUM: Bu scripti sahnedeki ARPlaneManager'ın olduğu objeye (Genelde "XR Origin" veya "AR Session Origin") ekle.
/// </summary>
public class ARPlaneSolidifier : MonoBehaviour
{
#if UNITY_XR_ARFOUNDATION
    private ARPlaneManager planeManager;

    void Awake()
    {
        planeManager = GetComponent<ARPlaneManager>();
        if (planeManager == null)
        {
            Debug.LogWarning("[ARPlaneSolidifier] Bu scriptin çalışması için objede ARPlaneManager olmalıdır!");
        }
    }

    void OnEnable()
    {
        if (planeManager != null)
            planeManager.planesChanged += OnPlanesChanged;
    }

    void OnDisable()
    {
        if (planeManager != null)
            planeManager.planesChanged -= OnPlanesChanged;
    }

    void OnPlanesChanged(ARPlanesChangedEventArgs args)
    {
        foreach (var plane in args.added)
        {
            EnsureCollider(plane);
        }
        foreach (var plane in args.updated)
        {
            // AR ortamı sürekli güncellendiği için MeshCollider'ın da şeklini güncelleriz
            UpdateCollider(plane);
        }
    }

    private void EnsureCollider(ARPlane plane)
    {
        BoxCollider col = plane.GetComponent<BoxCollider>();
        if (col == null)
        {
            col = plane.gameObject.AddComponent<BoxCollider>();
        }
    }

    private void UpdateCollider(ARPlane plane)
    {
        BoxCollider col = plane.GetComponent<BoxCollider>();
        if (col != null)
        {
            // MeshCollider çok ağırdır çünkü her güncellendiğinde tüm fizik haritası baştan hesaplanır (Lag yapar).
            // Onun yerine çok hafif olan BoxCollider kullanıyoruz.
            // Zemin düzlemini kaplayacak bir kutu oluşturuyoruz (5 cm kalınlığında).
            
            // plane.size -> x ve y olarak genişlik ve uzunluk verir.
            col.size = new Vector3(plane.size.x, 0.05f, plane.size.y);
            
            // plane.centerInPlaneSpace -> yerel uzayda (x, y) merkez noktasıdır.
            // Zemin kutusunu düzlemin hemen altına (Y ekseninde -0.025f) konumlandırıyoruz.
            col.center = new Vector3(plane.centerInPlaneSpace.x, -0.025f, plane.centerInPlaneSpace.y);
        }
    }
#endif
}
