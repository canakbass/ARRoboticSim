using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unity içinde hiçbir dış API kullanmadan, kendi Kinematik ve Yörünge motoruyla robotu kontrol eden Ana Script.
/// </summary>
public class RobotController : MonoBehaviour
{
    public enum RobotTaskType { MoveTo, Wait, Pick, Place }

    [System.Serializable]
    public class RobotTask
    {
        public RobotTaskType type;
        public float[] targetAnglesRad;
        public float waitTime;
    }

    [Header("Robot Eklemleri (ArticulationBody)")]
    [Tooltip("URDF'den gelen 6 eklemi buraya atayın.")]
    public ArticulationBody[] joints = new ArticulationBody[6];

    [Header("Dinamik Ayarları")]
    [Tooltip("Uç işlevcideki yük kütlesi (KG)")]
    public float payloadMass = 0f; 

    [Header("Motor (PID) Ayarları")]
    [Tooltip("Motorların yerçekimine yenilip sarkmasını engellemek için sertlik değeri.")]
    public float motorStiffness = 100000f;
    [Tooltip("Hareketin titremesini önleyen sönümleme değeri.")]
    public float motorDamping = 10000f;
    [Tooltip("Motorun üretebileceği maksimum güç.")]
    public float motorForceLimit = 10000f;

    // Gömülü Motorlar (API Yok!)
    private KinematicsEngine kinematics;
    private TrajectoryPlanner planner;
    
    private Coroutine trajectoryCoroutine;
    private ArticulationBody rootBody; // KÖK GÖVDE REFERANSI EKLENDİ

    private Vector3 lastPos;
    private Quaternion lastRot;
    
    // Gripper / Tutucu Mantığı
    private FixedJoint currentGrabJoint = null;
    private GameObject grabbedObject = null;
    
    private Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private Material errorMaterial;

    private void Awake()
    {
        kinematics = new KinematicsEngine();
        planner = new TrajectoryPlanner();
    }

    private void Start()
    {
        // 1. Dış taşıyıcıyı (AR Container) beton gibi yap
        Rigidbody parentRb = GetComponentInParent<Rigidbody>();
        if (parentRb != null)
        {
            parentRb.isKinematic = true; // Çarpışmalardan etkilenip sürüklenmeyi önler
        }

        ArticulationBody[] allBodies = GetComponentsInChildren<ArticulationBody>();
        foreach (var body in allBodies)
        {
            if (body.isRoot)
            {
                rootBody = body;
                
                // Tamamen hareketsiz yap! (Beton gibi)
                body.immovable = true; 
                body.useGravity = false;
                Debug.Log("<color=green>[RobotController]</color> Kök gövde Immovable yapıldı (Tamamen sabit).");
            }
            
            // Çarpışma dedektörünü tüm gövdelere ekle
            RobotCollisionDetector detector = body.gameObject.AddComponent<RobotCollisionDetector>();
            detector.mainController = this;
        }

        lastPos = transform.position;
        lastRot = transform.rotation;

        // 2. Robot sahneye yüklendiğinde zincir gibi yığılmasını engellemek için motorları kilitler
        InitializeMotors();

        // Renk değişimi için orijinal materyalleri kaydet
        foreach(var r in GetComponentsInChildren<Renderer>()) 
        {
            if (!r.gameObject.name.Contains("Ghost"))
                originalMaterials[r] = r.materials;
        }
        errorMaterial = new Material(Shader.Find("Standard"));
        errorMaterial.color = new Color(0.8f, 0.1f, 0.1f, 1f); // Kırmızımsı
    }

    private void FixedUpdate()
    {
        if (rootBody != null)
        {
            // Kullanıcı AR ile nesneyi eline alıp taşıdığında transform değişir.
            // Immovable bir ArticulationBody'nin fiziki dünyada da taşınması için 
            // TeleportRoot ile yeni konuma ışınlanması şarttır.
            float dist = Vector3.Distance(transform.position, lastPos);
            float ang = Quaternion.Angle(transform.rotation, lastRot);
            
            if (dist > 0.0001f || ang > 0.01f)
            {
                rootBody.TeleportRoot(transform.position, transform.rotation);
                lastPos = transform.position;
                lastRot = transform.rotation;
            }
        }
    }

    /// <summary>
    /// Motorları (ArticulationDrive) sertleştirerek yerçekimine karşı kilitler ve 0 pozisyonuna sabitler.
    /// </summary>
    private void InitializeMotors()
    {
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
            {
                ArticulationDrive drive = joints[i].xDrive;
                
                // Motorları çok sert ve sönümlemeli yap ki sarkmasın (Zincir gibi düşmesin)
                drive.stiffness = motorStiffness;
                drive.damping = motorDamping;
                drive.forceLimit = motorForceLimit;
                
                // Başlangıç pozisyonunu 0 derece (veya mevcut target) olarak kilitle
                drive.target = 0f; 
                
                joints[i].xDrive = drive;
            }
        }
        Debug.Log("<color=yellow>[RobotController]</color> Tüm motorlar yerçekimine karşı kilitlendi ve aktif edildi.");
    }

    /// <summary>
    /// Robotu verilen X,Y,Z konumuna ve Euler (Roll-Pitch-Yaw) oryantasyonuna hareket ettirir (Ters Kinematik - IK)
    /// </summary>
    public void MoveToIKTarget(Vector3 targetPos, Vector3 targetRPY, float duration = 2.0f, int steps = 100)
    {
        // 1. Eklemlerin mevcut açılarını radyan cinsinden oku
        float[] currentAnglesRad = new float[6];
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
                currentAnglesRad[i] = joints[i].xDrive.target * Mathf.Deg2Rad;
        }
        
        // 2. Kendi lokal matematik motorumuzda Inverse Kinematics çöz
        if (kinematics.InverseKinematics(targetPos, targetRPY, currentAnglesRad, out float[] solutionRad))
        {
            Debug.Log($"<color=green>[IK Başarılı]</color> Hedef açılar hesaplandı, yörünge planlanıyor...");
            MoveToAnglesSmoothRad(solutionRad, duration, steps);
        }
        else
        {
            Debug.LogWarning("[IK Başarısız] Hedef noktaya ulaşılamadı. Robotun çalışma alanı (workspace) dışında olabilir veya bir tekilliğe (singularity) takıldı.");
        }
    }

    /// <summary>
    /// İleri Kinematik testi için doğrudan açı vererek robotu hareket ettirir.
    /// </summary>
    public void MoveToAnglesSmoothDeg(float[] targetAnglesDeg, float duration = 2.0f, int steps = 100)
    {
        float[] targetAnglesRad = new float[6];
        for (int i = 0; i < 6; i++)
        {
            targetAnglesRad[i] = targetAnglesDeg[i] * Mathf.Deg2Rad;
        }
        MoveToAnglesSmoothRad(targetAnglesRad, duration, steps);
    }

    private bool isEmergencyStopped = false;

    public void TriggerEmergencyStop(string reason)
    {
        if (isEmergencyStopped) return; // Zaten durmuşsa tekrar tetikleme
        
        isEmergencyStopped = true;
        if (trajectoryCoroutine != null) StopCoroutine(trajectoryCoroutine);

        Debug.LogError($"<color=red>[ACİL DURDURMA]</color> {reason}");
        
        // Robotu kırmızıya boya
        foreach(var r in GetComponentsInChildren<Renderer>()) 
        {
            if (r.gameObject.name.Contains("Ghost") || !originalMaterials.ContainsKey(r)) continue;
            Material[] mats = new Material[r.materials.Length];
            for(int i=0; i<mats.Length; i++) mats[i] = errorMaterial;
            r.materials = mats;
        }
    }

    public void ResetEmergencyStop()
    {
        isEmergencyStopped = false;
        
        // Renkleri geri yükle
        foreach(var kvp in originalMaterials) 
        {
            if (kvp.Key != null) kvp.Key.materials = kvp.Value;
        }

        Debug.Log("<color=green>[RobotController]</color> Acil durdurma sıfırlandı. Robot tekrar harekete hazır.");
    }

    private void MoveToAnglesSmoothRad(float[] targetAnglesRad, float duration, int steps)
    {
        if (isEmergencyStopped)
        {
            Debug.LogWarning("Acil durdurma devrede! Hareket edilemez. Sistemi sıfırlayın.");
            return;
        }

        float[] currentAnglesRad = new float[6];
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
                currentAnglesRad[i] = joints[i].xDrive.target * Mathf.Deg2Rad;
        }

        // Kendi lokal yörünge motorumuzdan rotayı çıkar
        var trajectory = planner.PlanTrajectory(currentAnglesRad, targetAnglesRad, duration, steps);

        // Coroutine başlat
        if (trajectoryCoroutine != null) StopCoroutine(trajectoryCoroutine);
        trajectoryCoroutine = StartCoroutine(PlayTrajectory(trajectory));
    }

    public void ExecuteTaskSequence(List<RobotTask> tasks)
    {
        if (isEmergencyStopped) return;
        if (trajectoryCoroutine != null) StopCoroutine(trajectoryCoroutine);
        trajectoryCoroutine = StartCoroutine(PlayTaskSequence(tasks));
    }

    private IEnumerator PlayTaskSequence(List<RobotTask> tasks)
    {
        RobotUIManager ui = GetComponent<RobotUIManager>();
        
        for (int i = 0; i < tasks.Count; i++)
        {
            if (isEmergencyStopped) yield break;
            
            RobotTask task = tasks[i];
            if (ui != null) ui.UpdateTaskStatus($"Görev Çalışıyor... Adım {i + 1}/{tasks.Count} ({task.type})");

            switch (task.type)
            {
                case RobotTaskType.MoveTo:
                    // Hedef açıları al ve süre hesapla (kabaca mesafe bazlı veya sabit)
                    float[] currentAnglesRad = new float[6];
                    for (int j = 0; j < 6; j++) {
                        if (joints[j] != null) currentAnglesRad[j] = joints[j].xDrive.target * Mathf.Deg2Rad;
                    }
                    var trajectory = planner.PlanTrajectory(currentAnglesRad, task.targetAnglesRad, 2.0f, 100);
                    yield return StartCoroutine(PlayTrajectory(trajectory));
                    break;

                case RobotTaskType.Wait:
                    yield return new WaitForSeconds(task.waitTime);
                    break;

                case RobotTaskType.Pick:
                    if (currentGrabJoint == null && joints[5] != null)
                    {
                        Collider[] colliders = Physics.OverlapSphere(joints[5].transform.position, 0.2f);
                        foreach(var col in colliders)
                        {
                            Rigidbody rb = col.GetComponent<Rigidbody>();
                            if (rb != null && col.gameObject != this.gameObject && !col.transform.IsChildOf(this.transform) && !col.gameObject.name.ToLower().Contains("base"))
                            {
                                grabbedObject = col.gameObject;
                                currentGrabJoint = joints[5].gameObject.AddComponent<FixedJoint>();
                                currentGrabJoint.connectedBody = rb;
                                Debug.Log($"<color=green>[GRIPPER]</color> Nesne tutuldu: {grabbedObject.name}");
                                break;
                            }
                        }
                    }
                    yield return new WaitForSeconds(0.5f);
                    break;

                case RobotTaskType.Place:
                    if (currentGrabJoint != null)
                    {
                        Debug.Log($"<color=yellow>[GRIPPER]</color> Nesne bırakıldı: {grabbedObject.name}");
                        Destroy(currentGrabJoint);
                        currentGrabJoint = null;
                        grabbedObject = null;
                    }
                    yield return new WaitForSeconds(0.5f);
                    break;
            }
        }
        
        if (ui != null) ui.UpdateTaskStatus("Görev Başarıyla Tamamlandı!");
    }

    private IEnumerator PlayTrajectory(List<TrajectoryPlanner.TrajectoryPoint> trajectory)
    {
        int stepCount = trajectory.Count;
        float totalDuration = trajectory[stepCount - 1].time;
        float timer = 0f;
        int currentIndex = 0;

        while (timer < totalDuration)
        {
            timer += Time.fixedDeltaTime;

            while (currentIndex < stepCount - 1 && timer >= trajectory[currentIndex + 1].time)
            {
                currentIndex++;
            }

            if (currentIndex >= stepCount - 1) break;

            float t0 = trajectory[currentIndex].time;
            float t1 = trajectory[currentIndex + 1].time;
            float normalizedTime = (timer - t0) / (t1 - t0);

            float[] q0 = trajectory[currentIndex].positions;
            float[] q1 = trajectory[currentIndex + 1].positions;

            for (int i = 0; i < 6; i++)
            {
                if (joints[i] != null)
                {
                    float angle0Deg = q0[i] * Mathf.Rad2Deg;
                    float angle1Deg = q1[i] * Mathf.Rad2Deg;
                    
                    float currentTargetDeg = Mathf.Lerp(angle0Deg, angle1Deg, normalizedTime);

                    ArticulationDrive drive = joints[i].xDrive;
                    drive.target = currentTargetDeg;
                    joints[i].xDrive = drive;
                }
            }

            yield return new WaitForFixedUpdate();
        }

        // Hareketi kesin bitiş noktasında sabitle
        float[] finalQ = trajectory[stepCount - 1].positions;
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
            {
                ArticulationDrive drive = joints[i].xDrive;
                drive.target = finalQ[i] * Mathf.Rad2Deg;
                joints[i].xDrive = drive;
            }
        }
        
        // Son pozisyonda IK ve Tork testleri
        kinematics.ForwardKinematics(finalQ, out Matrix4x4 T, out Vector3 finalPos, out Vector3 finalRot);
        float[] torques = kinematics.CalculateDynamicsTorque(finalQ, payloadMass);

        Debug.Log($"<color=cyan>[Animasyon Bitti]</color> Ulaşılan FK Pozisyonu: X:{finalPos.x:F3}, Y:{finalPos.y:F3}, Z:{finalPos.z:F3}");
        Debug.Log($"<color=orange>[Dinamik (Statik)]</color> {payloadMass}kg Yük İçin Motor Torkları (Nm) -> J1:{torques[0]:F1} J2:{torques[1]:F1} J3:{torques[2]:F1} J4:{torques[3]:F1} J5:{torques[4]:F1} J6:{torques[5]:F1}");
        
        trajectoryCoroutine = null;
    }

    public void StopAllMovements()
    {
        if (trajectoryCoroutine != null) StopCoroutine(trajectoryCoroutine);
        
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
            {
                ArticulationDrive drive = joints[i].xDrive;
                drive.target = joints[i].jointPosition[0] * Mathf.Rad2Deg;
                joints[i].xDrive = drive;
            }
        }
    }

    public void GoToHomePosition()
    {
        MoveToAnglesSmoothDeg(new float[6] { 0, 0, 0, 0, 0, 0 }, 2.0f, 50);
    }

    public void SnapToHomePosition()
    {
        if (trajectoryCoroutine != null) StopCoroutine(trajectoryCoroutine);
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null)
            {
                ArticulationDrive drive = joints[i].xDrive;
                drive.target = 0;
                joints[i].xDrive = drive;
            }
        }
    }

    public Vector3 GetCurrentEndEffectorPosition()
    {
        float[] currentAnglesRad = new float[6];
        for (int i = 0; i < 6; i++)
        {
            if (joints[i] != null) currentAnglesRad[i] = joints[i].xDrive.target * Mathf.Deg2Rad;
        }
        kinematics.ForwardKinematics(currentAnglesRad, out Matrix4x4 T, out Vector3 pos, out Vector3 rot);
        return pos;
    }

    private Coroutine workspaceCoroutine;

    public void StartWorkspaceAnalysis(float stepDeg, System.Action<List<Vector3>, bool> onProgress)
    {
        if (workspaceCoroutine != null) StopCoroutine(workspaceCoroutine);
        workspaceCoroutine = StartCoroutine(WorkspaceCoroutine(stepDeg, onProgress));
    }

    private IEnumerator WorkspaceCoroutine(float stepDeg, System.Action<List<Vector3>, bool> onProgress)
    {
        List<Vector3> cloud = new List<Vector3>();
        float stepRad = stepDeg * Mathf.Deg2Rad;
        float[] testQ = new float[6];
        int iterationsThisFrame = 0;
        
        // Sadece J1, J2, J3 taranır (Ana hacim). J5=0 kalır. 
        for (float j1 = -180*Mathf.Deg2Rad; j1 <= 180*Mathf.Deg2Rad; j1 += stepRad)
        {
            testQ[0] = j1;
            for (float j2 = -130*Mathf.Deg2Rad; j2 <= 147*Mathf.Deg2Rad; j2 += stepRad)
            {
                testQ[1] = j2;
                for (float j3 = -145*Mathf.Deg2Rad; j3 <= 145*Mathf.Deg2Rad; j3 += stepRad)
                {
                    testQ[2] = j3;
                    
                    kinematics.ForwardKinematics(testQ, out _, out Vector3 pos, out _);
                    
                    // Noktayı dünya koordinatına çevirip çarpışma testi yap
                    Transform wsBase = transform.Find("base_link") != null ? transform.Find("base_link") : transform;
                    Vector3 worldPos = wsBase.TransformPoint(pos);
                    
                    bool hitObstacle = false;
                    // 1. Raycast (Duvarın arkasına veya masanın altına geçmeyi engellemek için)
                    if (Physics.Linecast(wsBase.position, worldPos, out RaycastHit lineHit))
                    {
                        if (lineHit.collider.gameObject != this.gameObject && !lineHit.collider.transform.IsChildOf(this.transform) && !lineHit.collider.gameObject.name.ToLower().Contains("base"))
                        {
                            hitObstacle = true;
                        }
                    }

                    // 2. OverlapSphere (Duvarın veya engelin tam içine girmeyi engellemek için)
                    if (!hitObstacle)
                    {
                        Collider[] hits = Physics.OverlapSphere(worldPos, 0.05f);
                        foreach(var h in hits)
                        {
                            if (h.gameObject != this.gameObject && !h.transform.IsChildOf(this.transform) && !h.gameObject.name.ToLower().Contains("base"))
                            {
                                hitObstacle = true;
                                break;
                            }
                        }
                    }

                    if (!hitObstacle)
                    {
                        cloud.Add(pos);
                    }
                    
                    iterationsThisFrame++;
                    // Her 2000 noktada bir UI'ı güncelle ve 1 frame bekle (Telefon donmasın)
                    if (iterationsThisFrame > 2000)
                    {
                        onProgress?.Invoke(cloud, false);
                        iterationsThisFrame = 0;
                        yield return null;
                    }
                }
            }
        }
        
        onProgress?.Invoke(cloud, true); // Analiz bitti
        workspaceCoroutine = null;
    }
}
