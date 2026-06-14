import numpy as np
from typing import List

class QuinticTrajectoryPlanner:
    """
    Trajectory planning using Quintic (5th order) polynomials for smooth velocity and acceleration profiles.
    """
    
    @staticmethod
    def plan_joint_trajectory(q_start: List[float], q_end: List[float], duration: float, steps: int) -> List[List[float]]:
        """
        Plans a quintic trajectory between two joint configurations.
        
        Args:
            q_start: Starting joint angles (List of 6 floats)
            q_end: Ending joint angles (List of 6 floats)
            duration: Total time for the movement in seconds.
            steps: Number of waypoints to generate.
            
        Returns:
            trajectory: List of joint angles over time.
        """
        if len(q_start) != len(q_end):
            raise ValueError("Start and end configurations must have the same number of joints.")
            
        n_joints = len(q_start)
        t_array = np.linspace(0, duration, steps)
        trajectory = np.zeros((steps, n_joints))
        
        for j in range(n_joints):
            # For quintic polynomial: q(t) = a0 + a1*t + a2*t^2 + a3*t^3 + a4*t^4 + a5*t^5
            # Boundary conditions:
            # q(0) = q_start, q(T) = q_end
            # v(0) = 0, v(T) = 0
            # a(0) = 0, a(T) = 0
            
            q0 = q_start[j]
            qf = q_end[j]
            T = duration
            
            a0 = q0
            a1 = 0
            a2 = 0
            a3 = 10 * (qf - q0) / (T**3)
            a4 = -15 * (qf - q0) / (T**4)
            a5 = 6 * (qf - q0) / (T**5)
            
            for i, t in enumerate(t_array):
                q_t = a0 + a1*t + a2*(t**2) + a3*(t**3) + a4*(t**4) + a5*(t**5)
                trajectory[i, j] = q_t
                
        return trajectory.tolist()
