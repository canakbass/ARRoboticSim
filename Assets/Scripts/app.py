from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
from typing import List, Optional

from kinematics import StaubliTX90Kinematics
from trajectory import QuinticTrajectoryPlanner
from workspace import WorkspaceAnalyzer
from dynamics import SimplifiedDynamics

app = FastAPI(
    title="Staubli TX90 Digital Twin API",
    description="Backend API for AR-based Digital Twin Simulator of Staubli TX90",
    version="1.0.0"
)

kinematics_engine = StaubliTX90Kinematics()
trajectory_planner = QuinticTrajectoryPlanner()
workspace_analyzer = WorkspaceAnalyzer(kinematics_engine)
dynamics_engine = SimplifiedDynamics(kinematics_engine)

# --- Pydantic Request/Response Models ---

class ForwardKinematicsRequest(BaseModel):
    joint_angles: List[float]

class ForwardKinematicsResponse(BaseModel):
    position: List[float]
    orientation_rpy: List[float]
    transformation_matrix: List[List[float]]
    dh_table: List[List[float]]

class InverseKinematicsRequest(BaseModel):
    position: List[float]
    orientation_rpy: List[float]
    initial_guess: Optional[List[float]] = None

class InverseKinematicsResponse(BaseModel):
    joint_angles: List[float]

class TrajectoryPlanRequest(BaseModel):
    q_start: List[float]
    q_end: List[float]
    duration: float
    steps: int

class TrajectoryPlanResponse(BaseModel):
    trajectory: List[List[float]]
    timestamps: List[float]

class WorkspaceRequest(BaseModel):
    num_samples: int = 5000

class WorkspaceResponse(BaseModel):
    point_cloud: List[List[float]]

class DynamicsRequest(BaseModel):
    joint_angles: List[float]
    payload_mass: float

class DynamicsResponse(BaseModel):
    joint_torques: List[float]

# --- API Endpoints ---

@app.post("/api/kinematics/forward", response_model=ForwardKinematicsResponse)
async def forward_kinematics(request: ForwardKinematicsRequest):
    """
    Computes Forward Kinematics for the Staubli TX90.
    """
    if len(request.joint_angles) != 6:
        raise HTTPException(status_code=400, detail="Exactly 6 joint angles are required.")
    
    try:
        T, pos, rpy = kinematics_engine.forward_kinematics(request.joint_angles)
        return ForwardKinematicsResponse(
            position=pos.tolist(),
            orientation_rpy=rpy.tolist(),
            transformation_matrix=T.tolist(),
            dh_table=kinematics_engine.dh_params
        )
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/api/kinematics/inverse", response_model=InverseKinematicsResponse)
async def inverse_kinematics(request: InverseKinematicsRequest):
    """
    Computes Inverse Kinematics using a robust numerical solver (Damped Least Squares).
    """
    if len(request.position) != 3 or len(request.orientation_rpy) != 3:
        raise HTTPException(status_code=400, detail="Position and orientation must each have exactly 3 elements.")
        
    try:
        q_sol = kinematics_engine.inverse_kinematics(
            request.position, 
            request.orientation_rpy, 
            request.initial_guess
        )
        return InverseKinematicsResponse(joint_angles=q_sol)
    except Exception as e:
        raise HTTPException(status_code=400, detail="IK Solver failed: " + str(e))

@app.post("/api/trajectory/plan", response_model=TrajectoryPlanResponse)
async def plan_trajectory(request: TrajectoryPlanRequest):
    """
    Generates a smooth quintic joint trajectory between two configurations.
    """
    if len(request.q_start) != 6 or len(request.q_end) != 6:
        raise HTTPException(status_code=400, detail="Start and end joint angles must have exactly 6 elements.")
    if request.duration <= 0 or request.steps < 2:
        raise HTTPException(status_code=400, detail="Duration must be > 0 and steps >= 2.")
        
    try:
        traj = trajectory_planner.plan_joint_trajectory(
            request.q_start, 
            request.q_end, 
            request.duration, 
            request.steps
        )
        # Create timestamps list for Unity to know exact timing of each step
        step_time = request.duration / (request.steps - 1)
        timestamps = [i * step_time for i in range(request.steps)]
        
        return TrajectoryPlanResponse(
            trajectory=traj,
            timestamps=timestamps
        )
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/api/workspace/generate", response_model=WorkspaceResponse)
async def generate_workspace(request: WorkspaceRequest):
    """
    Generates a reachable workspace point cloud using Monte Carlo sampling.
    """
    if request.num_samples <= 0 or request.num_samples > 50000:
        raise HTTPException(status_code=400, detail="num_samples must be between 1 and 50000.")
        
    try:
        points = workspace_analyzer.generate_point_cloud(request.num_samples)
        return WorkspaceResponse(point_cloud=points)
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/api/dynamics/torque", response_model=DynamicsResponse)
async def calculate_torque(request: DynamicsRequest):
    """
    Calculates the static joint torques required to hold a given payload mass.
    """
    if len(request.joint_angles) != 6:
        raise HTTPException(status_code=400, detail="Exactly 6 joint angles are required.")
    if request.payload_mass < 0:
        raise HTTPException(status_code=400, detail="Payload mass cannot be negative.")
        
    try:
        torques = dynamics_engine.calculate_static_torques(
            request.joint_angles, 
            request.payload_mass
        )
        return DynamicsResponse(joint_torques=torques)
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.get("/")
async def root():
    return {"message": "Staubli TX90 Backend is running. Access Swagger UI at /docs"}
