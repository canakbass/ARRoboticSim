using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json; // Unity Package Manager'dan 'Newtonsoft.Json' paketini kurmalısın (com.unity.nuget.newtonsoft-json)

// --- DTOs (Data Transfer Objects) ---

[Serializable]
public class ForwardKinematicsRequest
{
    public List<float> joint_angles;
}

[Serializable]
public class ForwardKinematicsResponse
{
    public List<float> position;
    public List<float> orientation_rpy;
    public List<List<float>> transformation_matrix;
    public List<List<float>> dh_table;
}

[Serializable]
public class InverseKinematicsRequest
{
    public List<float> position;
    public List<float> orientation_rpy;
    public List<float> initial_guess;
}

[Serializable]
public class InverseKinematicsResponse
{
    public List<float> joint_angles;
}

[Serializable]
public class TrajectoryPlanRequest
{
    public List<float> q_start;
    public List<float> q_end;
    public float duration;
    public int steps;
}

[Serializable]
public class TrajectoryPlanResponse
{
    public List<List<float>> trajectory;
    public List<float> timestamps;
}

[Serializable]
public class WorkspaceRequest
{
    public int num_samples = 5000;
}

[Serializable]
public class WorkspaceResponse
{
    public List<List<float>> point_cloud;
}

[Serializable]
public class DynamicsRequest
{
    public List<float> joint_angles;
    public float payload_mass;
}

[Serializable]
public class DynamicsResponse
{
    public List<float> joint_torques;
}

// --- API Manager Singleton ---

public class ApiManager : MonoBehaviour
{
    public static ApiManager Instance { get; private set; }

    [Header("API Settings")]
    [Tooltip("Android cihazdan PC'ye bağlanırken localhost yerine PC'nin yerel IP adresini (örn: 192.168.1.100) yazmalısın.")]
    public string baseUrl = "http://localhost:8000";
    public int timeoutSeconds = 10;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // Sahneler arası geçişte silinmemesi için
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Async/Task mimarisi ile non-blocking HTTP POST isteği atar.
    /// JsonUtility yerine iç içe listeleri (List<List<float>>) destekleyen Newtonsoft.Json kullanıldı.
    /// </summary>
    private async Task<TResponse> PostAsync<TRequest, TResponse>(string endpoint, TRequest requestData)
    {
        string url = baseUrl + endpoint;
        string jsonData = JsonConvert.SerializeObject(requestData);
        
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonData);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = timeoutSeconds;

            // İsteği gönder ve bitene kadar bekle (oyunu dondurmaz)
            var operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                await Task.Yield();
            }

            // Hata Yönetimi
            if (request.result == UnityWebRequest.Result.ConnectionError || 
                request.result == UnityWebRequest.Result.ProtocolError || 
                request.result == UnityWebRequest.Result.DataProcessingError)
            {
                Debug.LogError($"[ApiManager] Bağlantı Hatası ({endpoint}): {request.error}");
                if (request.downloadHandler != null && !string.IsNullOrEmpty(request.downloadHandler.text))
                {
                    Debug.LogError($"[ApiManager] Hata Detayı: {request.downloadHandler.text}");
                }
                throw new Exception($"API Request Failed: {request.error}");
            }

            // Başarılı yanıtı Parse et
            string jsonResponse = request.downloadHandler.text;
            TResponse responseData = JsonConvert.DeserializeObject<TResponse>(jsonResponse);
            return responseData;
        }
    }

    // --- Public API Methods ---

    public async Task<ForwardKinematicsResponse> GetForwardKinematics(List<float> jointAngles)
    {
        var req = new ForwardKinematicsRequest { joint_angles = jointAngles };
        return await PostAsync<ForwardKinematicsRequest, ForwardKinematicsResponse>("/api/kinematics/forward", req);
    }

    public async Task<InverseKinematicsResponse> GetInverseKinematics(List<float> pos, List<float> rpy, List<float> initialGuess = null)
    {
        var req = new InverseKinematicsRequest 
        { 
            position = pos, 
            orientation_rpy = rpy,
            initial_guess = initialGuess
        };
        return await PostAsync<InverseKinematicsRequest, InverseKinematicsResponse>("/api/kinematics/inverse", req);
    }

    public async Task<TrajectoryPlanResponse> PlanTrajectory(List<float> qStart, List<float> qEnd, float duration, int steps)
    {
        var req = new TrajectoryPlanRequest 
        { 
            q_start = qStart, 
            q_end = qEnd, 
            duration = duration, 
            steps = steps 
        };
        return await PostAsync<TrajectoryPlanRequest, TrajectoryPlanResponse>("/api/trajectory/plan", req);
    }

    public async Task<WorkspaceResponse> GenerateWorkspace(int numSamples = 5000)
    {
        var req = new WorkspaceRequest { num_samples = numSamples };
        return await PostAsync<WorkspaceRequest, WorkspaceResponse>("/api/workspace/generate", req);
    }

    public async Task<DynamicsResponse> CalculateTorque(List<float> jointAngles, float payloadMass)
    {
        var req = new DynamicsRequest 
        { 
            joint_angles = jointAngles, 
            payload_mass = payloadMass 
        };
        return await PostAsync<DynamicsRequest, DynamicsResponse>("/api/dynamics/torque", req);
    }
}
