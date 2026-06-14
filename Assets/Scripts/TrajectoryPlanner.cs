using System.Collections.Generic;

/// <summary>
/// Quintic (5. Derece) polinom kullanarak sarsıntısız yörünge üretir.
/// </summary>
public class TrajectoryPlanner
{
    public struct TrajectoryPoint
    {
        public float[] positions; // 6 eklemin o anki radyan açısı
        public float time;        // O anın zaman damgası
    }

    /// <summary>
    /// Başlangıç ve bitiş açıları arasında yumuşak hız ve ivme profilli (v=0, a=0 başlangıç/bitiş) yörünge üretir.
    /// </summary>
    public List<TrajectoryPoint> PlanTrajectory(float[] qStart, float[] qEnd, float duration, int steps)
    {
        List<TrajectoryPoint> trajectory = new List<TrajectoryPoint>(steps);
        
        float[] a0 = new float[6];
        float[] a3 = new float[6];
        float[] a4 = new float[6];
        float[] a5 = new float[6];

        float T = duration;
        float T3 = T * T * T;
        float T4 = T3 * T;
        float T5 = T4 * T;

        for (int j = 0; j < 6; j++)
        {
            float q0 = qStart[j];
            float qf = qEnd[j];
            
            a0[j] = q0;
            // a1 ve a2 sıfırdır çünkü başlangıç hızı ve ivmesi sıfır kabul ediliyor.
            a3[j] = 10f * (qf - q0) / T3;
            a4[j] = -15f * (qf - q0) / T4;
            a5[j] = 6f * (qf - q0) / T5;
        }

        for (int i = 0; i < steps; i++)
        {
            float t = (i / (float)(steps - 1)) * duration;
            float t2 = t * t;
            float t3 = t2 * t;
            float t4 = t3 * t;
            float t5 = t4 * t;

            float[] q_t = new float[6];
            for (int j = 0; j < 6; j++)
            {
                q_t[j] = a0[j] + a3[j] * t3 + a4[j] * t4 + a5[j] * t5;
            }

            trajectory.Add(new TrajectoryPoint { positions = q_t, time = t });
        }

        return trajectory;
    }
}
