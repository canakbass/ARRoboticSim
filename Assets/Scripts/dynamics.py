import numpy as np
from typing import List
from kinematics import StaubliTX90Kinematics

class SimplifiedDynamics:
    """
    Simplified dynamics engine for calculating required joint torques.
    """
    def __init__(self, kinematics: StaubliTX90Kinematics):
        self.kin = kinematics
        self.gravity = 9.81 # m/s^2

    def calculate_static_torques(self, joint_angles: List[float], payload_mass: float) -> List[float]:
        """
        Calculates the static joint torques required to hold a payload at the end effector.
        Uses the Jacobian Transpose method: Tau = J^T * F
        where F is the force vector applied at the end effector.
        
        Args:
            joint_angles: List of 6 joint angles in radians.
            payload_mass: Mass of the payload in kg.
            
        Returns:
            torques: List of 6 joint torques in Nm.
        """
        # Calculate Jacobian at current configuration
        J = self.kin._calculate_jacobian(np.array(joint_angles))
        
        # Force vector at end effector due to gravity [Fx, Fy, Fz, Mx, My, Mz]
        # Assuming Z is up, gravity acts downwards
        force = np.array([0, 0, -payload_mass * self.gravity, 0, 0, 0])
        
        # Static torque calculation: Tau = -J^T * F_ext
        # To counteract the downward force of the payload, we calculate the required joint torques
        torques = -np.dot(J.T, force)
        
        return torques.tolist()
