using UnityEngine;
using System;

/// <summary>
/// Stäubli TX90 için 0 gecikmeli, Unity içine gömülü (Standalone) Kinematik ve Dinamik Motoru.
/// Bellek tahsisi (GC Allocation) yapmamak için matris işlemleri pre-allocated dizilerle gerçekleştirilir.
/// </summary>
public class KinematicsEngine
{
    // DH Parameters (TX90)
    private readonly float d1 = 0.478f;
    private readonly float a1 = 0.050f; // Omuz kaçıklığı (URDF joint_2, x)
    private readonly float d2 = 0.050f; // Dirsek yana kaçıklığı (URDF joint_3, y)
    private readonly float a2 = 0.425f;
    private readonly float d4 = 0.425f;
    private readonly float d6 = 0.100f; // Uç işlevci ofseti

    // DH Tablosu: theta_offset, d, a, alpha
    private readonly float[,] dh = new float[6, 4];

    // IK Çözücüsü için önceden tahsis edilmiş (Pre-allocated) bellek (Garbage Collector'ı yormamak için)
    private float[,] J = new float[6, 6];
    private float[,] JT = new float[6, 6];
    private float[,] JJT = new float[6, 6];
    private float[,] J_inv = new float[6, 6]; 
    private float[] err = new float[6];
    private float[] dq = new float[6];
    private float[] q_plus = new float[6];

    public KinematicsEngine()
    {
        // J1
        dh[0, 0] = 0f;               dh[0, 1] = d1; dh[0, 2] = a1; dh[0, 3] = -Mathf.PI / 2f;
        // J2
        dh[1, 0] = -Mathf.PI / 2f;   dh[1, 1] = d2; dh[1, 2] = a2; dh[1, 3] = 0f;
        // J3
        dh[2, 0] = Mathf.PI / 2f;    dh[2, 1] = 0f; dh[2, 2] = 0f; dh[2, 3] = Mathf.PI / 2f;
        // J4
        dh[3, 0] = 0f;               dh[3, 1] = d4; dh[3, 2] = 0f; dh[3, 3] = -Mathf.PI / 2f;
        // J5
        dh[4, 0] = 0f;               dh[4, 1] = 0f; dh[4, 2] = 0f; dh[4, 3] = Mathf.PI / 2f;
        // J6
        dh[5, 0] = 0f;               dh[5, 1] = d6; dh[5, 2] = 0f; dh[5, 3] = 0f;
    }

    /// <summary>
    /// İleri Kinematik (FK): Eklem açılarını alır, XYZ pozisyonunu ve RPY oryantasyonunu döndürür.
    /// </summary>
    public void ForwardKinematics(float[] jointAngles, out Matrix4x4 T, out Vector3 position, out Vector3 rpy)
    {
        T = Matrix4x4.identity;
        for (int i = 0; i < 6; i++)
        {
            float theta = jointAngles[i] + dh[i, 0];
            float d = dh[i, 1];
            float a = dh[i, 2];
            float alpha = dh[i, 3];

            float ct = Mathf.Cos(theta);
            float st = Mathf.Sin(theta);
            float ca = Mathf.Cos(alpha);
            float sa = Mathf.Sin(alpha);

            Matrix4x4 Ai = new Matrix4x4();
            Ai.SetRow(0, new Vector4(ct, -st * ca, st * sa, a * ct));
            Ai.SetRow(1, new Vector4(st, ct * ca, -ct * sa, a * st));
            Ai.SetRow(2, new Vector4(0, sa, ca, d));
            Ai.SetRow(3, new Vector4(0, 0, 0, 1));

            T = T * Ai;
        }

        position = new Vector3(T.m03, T.m13, T.m23);
        rpy = RotationMatrixToRPY(T);
    }

    /// <summary>
    /// Ters Kinematik (IK): Damped Least Squares (DLS) Jacobian tabanlı sayısal çözücü.
    /// </summary>
    public bool InverseKinematics(Vector3 targetPos, Vector3 targetRPY, float[] initialGuess, out float[] solution)
    {
        solution = new float[6];
        Array.Copy(initialGuess, solution, 6);
        
        Matrix4x4 targetT = RPYToTransformationMatrix(targetPos, targetRPY);
        
        int maxIter = 100;
        float tolerance = 1e-4f;
        float damping = 0.05f; // Stabilite için sönümleme
        float lambdaSq = damping * damping;

        for (int iter = 0; iter < maxIter; iter++)
        {
            ForwardKinematics(solution, out Matrix4x4 currentT, out Vector3 currentPos, out Vector3 currentRPY);
            
            // Konum Hatası
            err[0] = targetPos.x - currentPos.x;
            err[1] = targetPos.y - currentPos.y;
            err[2] = targetPos.z - currentPos.z;
            
            // Oryantasyon Hatası (Küçük açı yaklaşımı)
            Matrix4x4 R_err = Multiply3x3(targetT, Transpose3x3(currentT));
            err[3] = (R_err.m21 - R_err.m12) * 0.5f;
            err[4] = (R_err.m02 - R_err.m20) * 0.5f;
            err[5] = (R_err.m10 - R_err.m01) * 0.5f;
            
            float sqErr = err[0]*err[0] + err[1]*err[1] + err[2]*err[2] + err[3]*err[3] + err[4]*err[4] + err[5]*err[5];
            if (sqErr < tolerance * tolerance)
            {
                return true; // Çözüm yakınsadı (Converged)
            }
            
            CalculateJacobian(solution, ref J);
            Transpose6x6(J, ref JT);
            Multiply6x6(J, JT, ref JJT);
            
            // Damping ekle (J*J^T + lambda^2 * I)
            for(int i=0; i<6; i++) JJT[i,i] += lambdaSq;
            
            Invert6x6(JJT, ref J_inv);
            
            // Pseudo Inverse = J^T * (J*J^T + lambda^2 * I)^-1
            float[,] pseudoInv = new float[6,6];
            Multiply6x6(JT, J_inv, ref pseudoInv);
            
            // dq = pseudoInv * err
            Multiply6x6Vector(pseudoInv, err, ref dq);
            
            for(int i=0; i<6; i++) solution[i] += dq[i];
        }
        
        return false; // Yakınsamadı
    }

    /// <summary>
    /// Statik Dinamik: Verilen yük (payload) kütlesine karşılık eklem torklarını hesaplar (Tau = J^T * F)
    /// </summary>
    public float[] CalculateDynamicsTorque(float[] jointAngles, float payloadMass)
    {
        CalculateJacobian(jointAngles, ref J);
        Transpose6x6(J, ref JT);
        
        float gravity = 9.81f;
        // Z yönünde aşağıya doğru yerçekimi kuvveti (Fx, Fy, Fz, Mx, My, Mz)
        float[] force = new float[6] { 0, 0, -payloadMass * gravity, 0, 0, 0 };
        float[] torques = new float[6];
        
        Multiply6x6Vector(JT, force, ref torques);
        for(int i=0; i<6; i++) torques[i] = -torques[i]; // Kuvveti karşılamak için gereken tork
        
        return torques;
    }

    private void CalculateJacobian(float[] q, ref float[,] J_out)
    {
        float delta = 1e-4f;
        ForwardKinematics(q, out Matrix4x4 T_base, out Vector3 pos_base, out _);
        
        for (int i = 0; i < 6; i++)
        {
            Array.Copy(q, q_plus, 6);
            q_plus[i] += delta;
            
            ForwardKinematics(q_plus, out Matrix4x4 T_plus, out Vector3 pos_plus, out _);
            
            J_out[0, i] = (pos_plus.x - pos_base.x) / delta;
            J_out[1, i] = (pos_plus.y - pos_base.y) / delta;
            J_out[2, i] = (pos_plus.z - pos_base.z) / delta;
            
            Matrix4x4 R_diff = Multiply3x3(T_plus, Transpose3x3(T_base));
            J_out[3, i] = (R_diff.m21 - R_diff.m12) * 0.5f / delta;
            J_out[4, i] = (R_diff.m02 - R_diff.m20) * 0.5f / delta;
            J_out[5, i] = (R_diff.m10 - R_diff.m01) * 0.5f / delta;
        }
    }

    private Vector3 RotationMatrixToRPY(Matrix4x4 R)
    {
        float sy = Mathf.Sqrt(R.m00 * R.m00 + R.m10 * R.m10);
        bool singular = sy < 1e-6;
        float x, y, z;

        if (!singular)
        {
            x = Mathf.Atan2(R.m21, R.m22);
            y = Mathf.Atan2(-R.m20, sy);
            z = Mathf.Atan2(R.m10, R.m00);
        }
        else
        {
            x = Mathf.Atan2(-R.m12, R.m11);
            y = Mathf.Atan2(-R.m20, sy);
            z = 0;
        }
        return new Vector3(x, y, z);
    }

    private Matrix4x4 RPYToTransformationMatrix(Vector3 pos, Vector3 rpy)
    {
        float cr = Mathf.Cos(rpy.x), sr = Mathf.Sin(rpy.x);
        float cp = Mathf.Cos(rpy.y), sp = Mathf.Sin(rpy.y);
        float cy = Mathf.Cos(rpy.z), sy = Mathf.Sin(rpy.z);
        
        Matrix4x4 Rx = Matrix4x4.identity;
        Rx.m11 = cr; Rx.m12 = -sr;
        Rx.m21 = sr; Rx.m22 = cr;
        
        Matrix4x4 Ry = Matrix4x4.identity;
        Ry.m00 = cp; Ry.m02 = sp;
        Ry.m20 = -sp; Ry.m22 = cp;
        
        Matrix4x4 Rz = Matrix4x4.identity;
        Rz.m00 = cy; Rz.m01 = -sy;
        Rz.m10 = sy; Rz.m11 = cy;
        
        Matrix4x4 R = Rz * Ry * Rx;
        R.m03 = pos.x;
        R.m13 = pos.y;
        R.m23 = pos.z;
        return R;
    }

    // --- Basit Matris Operasyonları (C# Standalone Matrix Math) ---
    private Matrix4x4 Multiply3x3(Matrix4x4 A, Matrix4x4 B)
    {
        Matrix4x4 C = new Matrix4x4();
        for(int r=0; r<3; r++)
            for(int c=0; c<3; c++)
                C[r,c] = A[r,0]*B[0,c] + A[r,1]*B[1,c] + A[r,2]*B[2,c];
        return C;
    }
    
    private Matrix4x4 Transpose3x3(Matrix4x4 A)
    {
        Matrix4x4 C = new Matrix4x4();
        for(int r=0; r<3; r++)
            for(int c=0; c<3; c++)
                C[r,c] = A[c,r];
        return C;
    }

    private void Transpose6x6(float[,] A, ref float[,] res)
    {
        for (int r = 0; r < 6; r++)
            for (int c = 0; c < 6; c++)
                res[r, c] = A[c, r];
    }

    private void Multiply6x6(float[,] A, float[,] B, ref float[,] res)
    {
        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
            {
                float sum = 0;
                for (int k = 0; k < 6; k++)
                    sum += A[r, k] * B[k, c];
                res[r, c] = sum;
            }
        }
    }
    
    private void Multiply6x6Vector(float[,] A, float[] v, ref float[] res)
    {
        for(int r=0; r<6; r++)
        {
            float sum = 0;
            for(int c=0; c<6; c++)
                sum += A[r,c] * v[c];
            res[r] = sum;
        }
    }

    /// Gauss-Jordan Eliminasyonu ile 6x6 Matris Ters Alma
    private void Invert6x6(float[,] A, ref float[,] res)
    {
        float[,] aug = new float[6, 12];
        for (int r = 0; r < 6; r++)
        {
            for (int c = 0; c < 6; c++)
                aug[r, c] = A[r, c];
            aug[r, r + 6] = 1f;
        }

        for (int i = 0; i < 6; i++)
        {
            float pivot = aug[i, i];
            if (Mathf.Abs(pivot) < 1e-8f) pivot = 1e-8f; // Sıfıra bölmeyi engelle
            
            for (int j = 0; j < 12; j++)
                aug[i, j] /= pivot;

            for (int k = 0; k < 6; k++)
            {
                if (k == i) continue;
                float factor = aug[k, i];
                for (int j = 0; j < 12; j++)
                    aug[k, j] -= factor * aug[i, j];
            }
        }

        for (int r = 0; r < 6; r++)
            for (int c = 0; c < 6; c++)
                res[r, c] = aug[r, c + 6];
    }
}
