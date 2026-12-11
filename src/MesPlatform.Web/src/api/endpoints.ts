import { apiClient } from './client';
import type {
  AlertDto,
  AlertSeverity,
  AlertStatus,
  AssignDowntimeReasonRequest,
  AuthResponse,
  CreateDowntimeReasonRequest,
  CreateMachineRequest,
  CreatePlantRequest,
  CreateProductionLineRequest,
  CreateShiftRequest,
  CreateUserRequest,
  CreateWorkOrderRequest,
  DashboardSummaryDto,
  DowntimeEventDto,
  DowntimeReasonDto,
  LineOeeReportDto,
  LoginRequest,
  MachineDto,
  MachineLiveStateDto,
  MachineOeeReportDto,
  MachineStatus,
  PlantDto,
  ProductionLineDto,
  RefreshTokenRequest,
  RoleDto,
  ShiftDto,
  ShiftOeeBreakdownDto,
  SimulatorCommandDto,
  SimulatorTriggerRequest,
  TelemetryPointDto,
  UpdateDowntimeReasonRequest,
  UpdateMachineRequest,
  UpdatePlantRequest,
  UpdateProductionLineRequest,
  UpdateShiftRequest,
  UpdateUserRequest,
  UpdateWorkOrderRequest,
  UserDto,
  WorkOrderDto,
  WorkOrderOeeReportDto,
  WorkOrderStatus,
} from '../types/mes';

// Auth
export const authApi = {
  login: (payload: LoginRequest) =>
    apiClient.post<AuthResponse>('/api/auth/login', payload).then((r) => r.data),
  refresh: (payload: RefreshTokenRequest) =>
    apiClient.post<AuthResponse>('/api/auth/refresh', payload).then((r) => r.data),
  revoke: () => apiClient.post<void>('/api/auth/revoke').then((r) => r.data),
  me: () => apiClient.get<UserDto>('/api/auth/me').then((r) => r.data),
};

// Users & Roles
export const usersApi = {
  getAll: () => apiClient.get<UserDto[]>('/api/users').then((r) => r.data),
  getById: (id: number) => apiClient.get<UserDto>(`/api/users/${id}`).then((r) => r.data),
  create: (payload: CreateUserRequest) =>
    apiClient.post<UserDto>('/api/users', payload).then((r) => r.data),
  update: (id: number, payload: UpdateUserRequest) =>
    apiClient.put<UserDto>(`/api/users/${id}`, payload).then((r) => r.data),
  delete: (id: number) => apiClient.delete<void>(`/api/users/${id}`).then((r) => r.data),
  getRoles: () => apiClient.get<RoleDto[]>('/api/users/roles').then((r) => r.data),
};

// Plants
export const plantsApi = {
  getAll: () => apiClient.get<PlantDto[]>('/api/plants').then((r) => r.data),
  getById: (id: number) => apiClient.get<PlantDto>(`/api/plants/${id}`).then((r) => r.data),
  create: (payload: CreatePlantRequest) =>
    apiClient.post<PlantDto>('/api/plants', payload).then((r) => r.data),
  update: (id: number, payload: UpdatePlantRequest) =>
    apiClient.put<PlantDto>(`/api/plants/${id}`, payload).then((r) => r.data),
  delete: (id: number) => apiClient.delete<void>(`/api/plants/${id}`).then((r) => r.data),
};

// Production Lines
export const productionLinesApi = {
  getAll: (plantId?: number) =>
    apiClient
      .get<ProductionLineDto[]>('/api/production-lines', { params: { plantId } })
      .then((r) => r.data),
  getById: (id: number) =>
    apiClient.get<ProductionLineDto>(`/api/production-lines/${id}`).then((r) => r.data),
  create: (payload: CreateProductionLineRequest) =>
    apiClient.post<ProductionLineDto>('/api/production-lines', payload).then((r) => r.data),
  update: (id: number, payload: UpdateProductionLineRequest) =>
    apiClient.put<ProductionLineDto>(`/api/production-lines/${id}`, payload).then((r) => r.data),
  delete: (id: number) =>
    apiClient.delete<void>(`/api/production-lines/${id}`).then((r) => r.data),
};

// Machines
export const machinesApi = {
  getAll: (params?: { plantId?: number; productionLineId?: number; status?: MachineStatus }) =>
    apiClient.get<MachineDto[]>('/api/machines', { params }).then((r) => r.data),
  getById: (id: number) => apiClient.get<MachineDto>(`/api/machines/${id}`).then((r) => r.data),
  create: (payload: CreateMachineRequest) =>
    apiClient.post<MachineDto>('/api/machines', payload).then((r) => r.data),
  update: (id: number, payload: UpdateMachineRequest) =>
    apiClient.put<MachineDto>(`/api/machines/${id}`, payload).then((r) => r.data),
  delete: (id: number) => apiClient.delete<void>(`/api/machines/${id}`).then((r) => r.data),
  updateStatus: (id: number, status: MachineStatus) =>
    apiClient.patch<MachineDto>(`/api/machines/${id}/status`, { status }).then((r) => r.data),
};

// Shifts
export const shiftsApi = {
  getAll: () => apiClient.get<ShiftDto[]>('/api/shifts').then((r) => r.data),
  getById: (id: number) => apiClient.get<ShiftDto>(`/api/shifts/${id}`).then((r) => r.data),
  create: (payload: CreateShiftRequest) =>
    apiClient.post<ShiftDto>('/api/shifts', payload).then((r) => r.data),
  update: (id: number, payload: UpdateShiftRequest) =>
    apiClient.put<ShiftDto>(`/api/shifts/${id}`, payload).then((r) => r.data),
  delete: (id: number) => apiClient.delete<void>(`/api/shifts/${id}`).then((r) => r.data),
};

// Downtime Reasons
export const downtimeReasonsApi = {
  getAll: () => apiClient.get<DowntimeReasonDto[]>('/api/downtime-reasons').then((r) => r.data),
  getById: (id: number) =>
    apiClient.get<DowntimeReasonDto>(`/api/downtime-reasons/${id}`).then((r) => r.data),
  create: (payload: CreateDowntimeReasonRequest) =>
    apiClient.post<DowntimeReasonDto>('/api/downtime-reasons', payload).then((r) => r.data),
  update: (id: number, payload: UpdateDowntimeReasonRequest) =>
    apiClient.put<DowntimeReasonDto>(`/api/downtime-reasons/${id}`, payload).then((r) => r.data),
  delete: (id: number) =>
    apiClient.delete<void>(`/api/downtime-reasons/${id}`).then((r) => r.data),
};

// Work Orders
export const workOrdersApi = {
  getAll: (params?: { machineId?: number; status?: WorkOrderStatus }) =>
    apiClient.get<WorkOrderDto[]>('/api/work-orders', { params }).then((r) => r.data),
  getById: (id: number) =>
    apiClient.get<WorkOrderDto>(`/api/work-orders/${id}`).then((r) => r.data),
  create: (payload: CreateWorkOrderRequest) =>
    apiClient.post<WorkOrderDto>('/api/work-orders', payload).then((r) => r.data),
  update: (id: number, payload: UpdateWorkOrderRequest) =>
    apiClient.put<WorkOrderDto>(`/api/work-orders/${id}`, payload).then((r) => r.data),
  delete: (id: number) => apiClient.delete<void>(`/api/work-orders/${id}`).then((r) => r.data),
  updateStatus: (id: number, status: WorkOrderStatus) =>
    apiClient
      .patch<WorkOrderDto>(`/api/work-orders/${id}/status`, { status })
      .then((r) => r.data),
};

// Telemetry
export const telemetryApi = {
  getLive: (params?: { plantId?: number; productionLineId?: number }) =>
    apiClient.get<MachineLiveStateDto[]>('/api/telemetry/live', { params }).then((r) => r.data),
  getMachineHistory: (
    machineId: number,
    params?: { fromUtc?: string; toUtc?: string; limit?: number },
  ) =>
    apiClient
      .get<TelemetryPointDto[]>(`/api/telemetry/machines/${machineId}`, { params })
      .then((r) => r.data),
};

// Downtime Events
export const downtimesApi = {
  getAll: (params?: {
    machineId?: number;
    productionLineId?: number;
    onlyOpen?: boolean;
    fromUtc?: string;
    toUtc?: string;
  }) => apiClient.get<DowntimeEventDto[]>('/api/downtimes', { params }).then((r) => r.data),
  getById: (id: number) =>
    apiClient.get<DowntimeEventDto>(`/api/downtimes/${id}`).then((r) => r.data),
  assignReason: (id: number, payload: AssignDowntimeReasonRequest) =>
    apiClient
      .patch<DowntimeEventDto>(`/api/downtimes/${id}/assign-reason`, payload)
      .then((r) => r.data),
};

// Alerts
export const alertsApi = {
  getAll: (params?: {
    machineId?: number;
    severity?: AlertSeverity;
    status?: AlertStatus;
    fromUtc?: string;
    toUtc?: string;
  }) => apiClient.get<AlertDto[]>('/api/alerts', { params }).then((r) => r.data),
  acknowledge: (id: number) =>
    apiClient.patch<AlertDto>(`/api/alerts/${id}/acknowledge`).then((r) => r.data),
  resolve: (id: number) =>
    apiClient.patch<AlertDto>(`/api/alerts/${id}/resolve`).then((r) => r.data),
};

// OEE
export const oeeApi = {
  getMachineOee: (machineId: number, params?: { fromUtc?: string; toUtc?: string }) =>
    apiClient
      .get<MachineOeeReportDto>(`/api/oee/machine/${machineId}`, { params })
      .then((r) => r.data),
  getLineOee: (productionLineId: number, params?: { fromUtc?: string; toUtc?: string }) =>
    apiClient
      .get<LineOeeReportDto>(`/api/oee/line/${productionLineId}`, { params })
      .then((r) => r.data),
  getWorkOrderOee: (workOrderId: number) =>
    apiClient.get<WorkOrderOeeReportDto>(`/api/oee/work-order/${workOrderId}`).then((r) => r.data),
  getShiftBreakdown: (params?: {
    date?: string;
    plantId?: number;
    productionLineId?: number;
    machineId?: number;
  }) =>
    apiClient
      .get<ShiftOeeBreakdownDto[]>('/api/oee/shifts', { params })
      .then((r) => r.data),
};

// Dashboard
export const dashboardApi = {
  getSummary: () =>
    apiClient.get<DashboardSummaryDto>('/api/dashboard/summary').then((r) => r.data),
};

// Reports
export const reportsApi = {
  exportOeeCsv: async (params?: {
    fromUtc?: string;
    toUtc?: string;
    plantId?: number;
    productionLineId?: number;
    fallbackFileName?: string;
  }): Promise<string> => {
    const { fallbackFileName, ...queryParams } = params ?? {};
    const response = await apiClient.get<Blob>('/api/reports/oee/export', {
      params: { format: 'csv', ...queryParams },
      responseType: 'blob',
    });

    const contentDisposition = response.headers['content-disposition'] as string | undefined;
    const match = contentDisposition?.match(/filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/i);
    const fileName =
      fallbackFileName ||
      match?.[1]?.replace(/['"]/g, '') ||
      `oee-report-${new Date().toISOString().slice(0, 10)}.csv`;

    const blobUrl = URL.createObjectURL(response.data);
    const link = document.createElement('a');
    link.href = blobUrl;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(blobUrl);
    return fileName;
  },
};

// Simulator
export const simulatorApi = {
  trigger: (payload: SimulatorTriggerRequest) =>
    apiClient.post<SimulatorCommandDto>('/api/simulator/trigger', payload).then((r) => r.data),
  getPendingCommands: () =>
    apiClient.get<SimulatorCommandDto[]>('/api/simulator/pending-commands').then((r) => r.data),
};
