import numpy as np
from typing import List
from kinematics import StaubliTX90Kinematics

class WorkspaceAnalyzer:
    """
    Analyzes the reachable workspace of the Staubli TX90 robot.
    """
    def __init__(self, kinematics: StaubliTX90Kinematics):
        self.kin = kinematics
        
        # Approximate Joint limits for Staubli TX90 in radians
        # J1: +/- 180 deg, J2: -130 to +147.5 deg, J3: +/- 145 deg
        # J4: +/- 270 deg, J5: -115 to +140 deg, J6: +/- 270 deg
        self.joint_limits = [
            (-180 * np.pi / 180, 180 * np.pi / 180),
            (-130 * np.pi / 180, 147.5 * np.pi / 180),
            (-145 * np.pi / 180, 145 * np.pi / 180),
            (-270 * np.pi / 180, 270 * np.pi / 180),
            (-115 * np.pi / 180, 140 * np.pi / 180),
            (-270 * np.pi / 180, 270 * np.pi / 180)
        ]

    def generate_point_cloud(self, num_samples: int = 5000) -> List[List[float]]:
        """
        Generates a reachable workspace point cloud using Monte Carlo sampling.
        Returns a list of [x, y, z] coordinates representing the boundary of reachability.
        
        Args:
            num_samples: Number of random joint configurations to test.
            
        Returns:
            point_cloud: List of [x, y, z] points in meters.
        """
        point_cloud = []
        for _ in range(num_samples):
            # Generate random joint angles uniformly distributed within the mechanical limits
            q = [np.random.uniform(limit[0], limit[1]) for limit in self.joint_limits]
            
            # Use the kinematics engine to find the end-effector position
            _, pos, _ = self.kin.forward_kinematics(q)
            point_cloud.append(pos.tolist())
            
        return point_cloud
