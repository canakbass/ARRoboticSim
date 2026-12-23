import numpy as np
import math
from typing import List, Tuple, Optional

class StaubliTX90Kinematics:
    """
    Kinematics engine for Stäubli TX90 using Standard Denavit-Hartenberg (DH) parameters.
    """
    def __init__(self):
        # Standard DH Parameters for Staubli TX90
        # Dimensions in meters
        self.d1 = 0.478
        self.a1 = 0.050 # Shoulder offset (URDF joint_2, x)
        self.d2 = 0.050 # Lateral elbow offset (URDF joint_3, y)
        self.a2 = 0.425
        self.d4 = 0.425
        self.d6 = 0.100 # End effector offset, adjust based on tool

        # DH Table: [theta_offset, d, a, alpha]
        self.dh_params = [
            [0,          self.d1, self.a1, -np.pi / 2],
            [-np.pi / 2, self.d2, self.a2, 0],
            [np.pi / 2,  0,       0,       np.pi / 2],
            [0,          self.d4, 0,       -np.pi / 2],
            [0,          0,       0,       np.pi / 2],
            [0,          self.d6, 0,       0]
        ]

    def forward_kinematics(self, joint_angles: List[float]) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
        """
        Calculates the Forward Kinematics.
        
        Args:
            joint_angles: List of 6 joint angles in radians.
            
        Returns:
            T: 4x4 Homogeneous Transformation Matrix
            position: [x, y, z] array
            rpy: [roll, pitch, yaw] array (in radians)
        """
        if len(joint_angles) != 6:
            raise ValueError("Exactly 6 joint angles are required.")
            
        T = np.eye(4)
        for i in range(6):
            theta = joint_angles[i] + self.dh_params[i][0]
            d = self.dh_params[i][1]
            a = self.dh_params[i][2]
            alpha = self.dh_params[i][3]
            
            ct = np.cos(theta)
            st = np.sin(theta)
            ca = np.cos(alpha)
            sa = np.sin(alpha)
            
            A_i = np.array([
                [ct, -st*ca,  st*sa, a*ct],
                [st,  ct*ca, -ct*sa, a*st],
                [0,   sa,     ca,    d   ],
                [0,   0,      0,     1   ]
            ])
            T = np.dot(T, A_i)
            
        position = T[:3, 3]
        rpy = self._rotation_matrix_to_rpy(T[:3, :3])
        return T, position, rpy
        
    def inverse_kinematics(self, target_pos: List[float], target_rpy: List[float], initial_guess: Optional[List[float]] = None) -> List[float]:
        """
        Calculates Inverse Kinematics using Damped Least Squares (Numerical approach).
        Suitable for general trajectories and avoids singularities.
        
        Args:
            target_pos: [x, y, z] in meters
            target_rpy: [roll, pitch, yaw] in radians
            initial_guess: Initial joint angles for the numerical solver.
            
        Returns:
            joint_angles: List of 6 joint angles in radians.
        """
        if initial_guess is None:
            q = np.zeros(6)
        else:
            q = np.array(initial_guess)
            
        target_T = self._rpy_to_transformation_matrix(target_pos, target_rpy)
        
        max_iter = 1000
        tolerance = 1e-4
        damping = 0.01
        
        for _ in range(max_iter):
            T_current, current_pos, _ = self.forward_kinematics(q.tolist())
            
            # Position error
            e_pos = np.array(target_pos) - current_pos
            
            # Orientation error
            R_current = T_current[:3, :3]
            R_target = target_T[:3, :3]
            R_err = np.dot(R_target, R_current.T)
            
            e_rot = np.array([
                R_err[2, 1] - R_err[1, 2],
                R_err[0, 2] - R_err[2, 0],
                R_err[1, 0] - R_err[0, 1]
            ]) * 0.5
            
            error = np.concatenate((e_pos, e_rot))
            
            if np.linalg.norm(error) < tolerance:
                return q.tolist()
                
            J = self._calculate_jacobian(q)
            
            # Damped Least Squares
            J_T = J.T
            lambda_sq = damping ** 2
            J_pseudo = np.dot(J_T, np.linalg.inv(np.dot(J, J_T) + lambda_sq * np.eye(6)))
            
            dq = np.dot(J_pseudo, error)
            q = q + dq
            
        raise Exception("Inverse kinematics did not converge. Try a different initial guess.")

    def _calculate_jacobian(self, q: np.ndarray) -> np.ndarray:
        """Calculates the numerical Jacobian matrix."""
        delta = 1e-5
        J = np.zeros((6, 6))
        T_base, pos_base, _ = self.forward_kinematics(q.tolist())
        
        for i in range(6):
            q_plus = q.copy()
            q_plus[i] += delta
            T_plus, pos_plus, _ = self.forward_kinematics(q_plus.tolist())
            
            # Linear velocity Jacobian
            J[:3, i] = (pos_plus - pos_base) / delta
            
            # Angular velocity Jacobian
            R_base = T_base[:3, :3]
            R_plus = T_plus[:3, :3]
            R_diff = np.dot(R_plus, R_base.T)
            
            w_err = np.array([
                R_diff[2, 1] - R_diff[1, 2],
                R_diff[0, 2] - R_diff[2, 0],
                R_diff[1, 0] - R_diff[0, 1]
            ]) * 0.5 / delta
            
            J[3:, i] = w_err
            
        return J

    def _rotation_matrix_to_rpy(self, R: np.ndarray) -> np.ndarray:
        """Converts Rotation Matrix to Roll-Pitch-Yaw angles."""
        sy = math.sqrt(R[0,0] * R[0,0] + R[1,0] * R[1,0])
        singular = sy < 1e-6
        if not singular:
            x = math.atan2(R[2,1], R[2,2]) # Roll
            y = math.atan2(-R[2,0], sy)    # Pitch
            z = math.atan2(R[1,0], R[0,0]) # Yaw
        else:
            x = math.atan2(-R[1,2], R[1,1])
            y = math.atan2(-R[2,0], sy)
            z = 0
        return np.array([x, y, z])

    def _rpy_to_transformation_matrix(self, pos: List[float], rpy: List[float]) -> np.ndarray:
        """Converts Position and RPY to a Homogeneous Transformation Matrix."""
        roll, pitch, yaw = rpy
        cr, sr = np.cos(roll), np.sin(roll)
        cp, sp = np.cos(pitch), np.sin(pitch)
        cy, sy = np.cos(yaw), np.sin(yaw)
        
        R_x = np.array([[1, 0, 0], [0, cr, -sr], [0, sr, cr]])
        R_y = np.array([[cp, 0, sp], [0, 1, 0], [-sp, 0, cp]])
        R_z = np.array([[cy, -sy, 0], [sy, cy, 0], [0, 0, 1]])
        
        R = np.dot(R_z, np.dot(R_y, R_x))
        T = np.eye(4)
        T[:3, :3] = R
        T[:3, 3] = pos
        return T
