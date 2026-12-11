// Domain Enums (serialized as strings via JsonStringEnumConverter)

export type RoleName = 'Admin' | 'ProductionManager' | 'Operator';

export type MachineStatus = 'Running' | 'Idle' | 'Down' | 'Maintenance';

export type AlertType =
  | 'HighTemperature'
  | 'LowSpeed'
  | 'ExtendedDowntime'
  | 'MachineFault';

export type AlertSeverity = 'Info' | 'Warning' | 'Critical';

export type AlertStatus = 'Active' | 'Acknowledged' | 'Resolved';

export type WorkOrderStatus = 'Planned' | 'InProgress' | 'Completed' | 'Cancelled';

export type SimulatorScenario =
  | 'normal'
  | 'overheat'
  | 'low_speed'
  | 'breakdown'
  | 'idle';

// Auth & Users

export interface LoginRequest {
  username: string;
  password: string;
}

export interface RefreshTokenRequest {
  refreshToken: string;
}

export interface UserDto {
  id: number;
  username: string;
  email: string;
  fullName: string;
  roleId: number;
  roleName: RoleName | string;
  assignedProductionLineId: number | null;
  assignedProductionLineName: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAtUtc: string;
  user: UserDto;
}

export interface CreateUserRequest {
  username: string;
  email: string;
  fullName: string;
  password: string;
  roleId: number;
  assignedProductionLineId: number | null;
  isActive?: boolean;
}

export interface UpdateUserRequest {
  email: string;
  fullName: string;
  password?: string | null;
  roleId: number;
  assignedProductionLineId: number | null;
  isActive: boolean;
}

export interface RoleDto {
  id: number;
  name: string;
  description: string | null;
}

// Plants

export interface PlantDto {
  id: number;
  code: string;
  name: string;
  location: string;
  description: string | null;
  isActive: boolean;
  lineCount: number;
  createdAtUtc: string;
}

export interface CreatePlantRequest {
  code: string;
  name: string;
  location: string;
  description?: string | null;
  isActive?: boolean;
}

export interface UpdatePlantRequest {
  code: string;
  name: string;
  location: string;
  description?: string | null;
  isActive: boolean;
}

// Production Lines

export interface ProductionLineDto {
  id: number;
  plantId: number;
  plantName: string;
  code: string;
  name: string;
  sectorType: string;
  isActive: boolean;
  machineCount: number;
  createdAtUtc: string;
}

export interface CreateProductionLineRequest {
  plantId: number;
  code: string;
  name: string;
  sectorType: string;
  isActive?: boolean;
}

export interface UpdateProductionLineRequest {
  plantId: number;
  code: string;
  name: string;
  sectorType: string;
  isActive: boolean;
}

// Machines

export interface ActiveWorkOrderSummaryDto {
  id: number;
  orderNumber: string;
  productCode: string;
  productName: string;
  targetQuantity: number;
  producedQuantity: number;
  scrapQuantity: number;
  completionPercentage: number;
}

export interface MachineDto {
  id: number;
  productionLineId: number;
  productionLineName: string;
  plantId: number;
  plantName: string;
  code: string;
  name: string;
  machineType: string;
  idealCycleTimeSeconds: number;
  maxTemperatureThreshold: number;
  minSpeedThreshold: number;
  maxDowntimeAlertMinutes: number;
  status: MachineStatus;
  isActive: boolean;
  activeWorkOrderSummary: ActiveWorkOrderSummaryDto | null;
  createdAtUtc: string;
}

export interface CreateMachineRequest {
  productionLineId: number;
  code: string;
  name: string;
  machineType: string;
  idealCycleTimeSeconds: number;
  maxTemperatureThreshold: number;
  minSpeedThreshold: number;
  maxDowntimeAlertMinutes?: number;
  isActive?: boolean;
}

export interface UpdateMachineRequest {
  productionLineId: number;
  code: string;
  name: string;
  machineType: string;
  idealCycleTimeSeconds: number;
  maxTemperatureThreshold: number;
  minSpeedThreshold: number;
  maxDowntimeAlertMinutes: number;
  isActive: boolean;
}

export interface UpdateMachineStatusRequest {
  status: MachineStatus;
}

// Shifts

export interface ShiftDto {
  id: number;
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  crossesMidnight: boolean;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateShiftRequest {
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  crossesMidnight: boolean;
  isActive?: boolean;
}

export interface UpdateShiftRequest {
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  crossesMidnight: boolean;
  isActive: boolean;
}

// Work Orders

export interface WorkOrderDto {
  id: number;
  orderNumber: string;
  machineId: number;
  machineCode: string;
  machineName: string;
  shiftId: number | null;
  shiftName: string | null;
  productCode: string;
  productName: string;
  targetQuantity: number;
  producedQuantity: number;
  scrapQuantity: number;
  completionPercentage: number;
  plannedStartUtc: string;
  plannedEndUtc: string;
  actualStartUtc: string | null;
  actualEndUtc: string | null;
  status: WorkOrderStatus;
  createdAtUtc: string;
}

export interface CreateWorkOrderRequest {
  orderNumber: string;
  machineId: number;
  shiftId: number | null;
  productCode: string;
  productName: string;
  targetQuantity: number;
  plannedStartUtc: string;
  plannedEndUtc: string;
}

export interface UpdateWorkOrderRequest {
  orderNumber: string;
  machineId: number;
  shiftId: number | null;
  productCode: string;
  productName: string;
  targetQuantity: number;
  producedQuantity: number;
  scrapQuantity: number;
  plannedStartUtc: string;
  plannedEndUtc: string;
}

export interface UpdateWorkOrderStatusRequest {
  status: WorkOrderStatus;
}

// Telemetry & Live State

export interface TelemetryPointDto {
  id: number;
  machineId: number;
  workOrderId: number | null;
  timestamp: string;
  status: MachineStatus;
  speed: number;
  temperature: number;
  goodCountDelta: number;
  scrapCountDelta: number;
}

export interface MachineLiveStateDto {
  machineId: number;
  machineCode: string;
  machineName: string;
  machineType: string;
  productionLineId: number;
  productionLineName: string;
  plantId: number;
  plantName: string;
  status: MachineStatus;
  speed: number;
  temperature: number;
  idealCycleTimeSeconds: number;
  maxTemperatureThreshold: number;
  minSpeedThreshold: number;
  lastUpdatedUtc: string;
  activeWorkOrderId: number | null;
  activeWorkOrderNumber: string | null;
  productName: string | null;
  targetQuantity: number | null;
  producedQuantity: number | null;
  scrapQuantity: number | null;
  completionPercentage: number | null;
  currentOeePercent: number;
  availabilityPercent: number;
  performancePercent: number;
  qualityPercent: number;
}

export interface MachineStatusChangedPayload {
  machineId: number;
  machineCode: string;
  productionLineId: number;
  plantId: number;
  oldStatus: MachineStatus;
  newStatus: MachineStatus;
  changedAtUtc: string;
}

// Downtime Reasons & Events

export interface DowntimeReasonDto {
  id: number;
  code: string;
  name: string;
  category: string;
  isPlanned: boolean;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateDowntimeReasonRequest {
  code: string;
  name: string;
  category: string;
  isPlanned: boolean;
  isActive?: boolean;
}

export interface UpdateDowntimeReasonRequest {
  code: string;
  name: string;
  category: string;
  isPlanned: boolean;
  isActive: boolean;
}

export interface DowntimeEventDto {
  id: number;
  machineId: number;
  machineCode: string;
  machineName: string;
  productionLineId: number;
  workOrderId: number | null;
  workOrderNumber: string | null;
  shiftId: number | null;
  shiftName: string | null;
  downtimeReasonId: number | null;
  downtimeReasonCode: string | null;
  downtimeReasonName: string | null;
  isPlanned: boolean | null;
  startedAtUtc: string;
  endedAtUtc: string | null;
  durationSeconds: number;
  isOpen: boolean;
  notes: string | null;
  assignedByUserId: number | null;
  assignedByUsername: string | null;
}

export interface AssignDowntimeReasonRequest {
  downtimeReasonId: number;
  notes?: string | null;
}

// Alerts

export interface AlertDto {
  id: number;
  machineId: number;
  machineCode: string;
  machineName: string;
  productionLineId: number;
  productionLineName: string;
  plantId: number;
  alertType: AlertType;
  severity: AlertSeverity;
  status: AlertStatus;
  title: string;
  message: string;
  triggeredValue: number | null;
  thresholdValue: number | null;
  createdAtUtc: string;
  acknowledgedAtUtc: string | null;
  acknowledgedByUserId: number | null;
  acknowledgedByUsername: string | null;
  resolvedAtUtc: string | null;
  resolvedByUserId: number | null;
  resolvedByUsername: string | null;
}

// OEE

export interface OeeMetricsDto {
  availabilityPercent: number;
  performancePercent: number;
  qualityPercent: number;
  oeePercent: number;
  plannedTimeSeconds: number;
  actualRunTimeSeconds: number;
  unplannedDowntimeSeconds: number;
  plannedDowntimeSeconds: number;
  goodCount: number;
  scrapCount: number;
  totalCount: number;
}

export interface MachineOeeReportDto {
  machineId: number;
  machineCode: string;
  machineName: string;
  productionLineId: number;
  productionLineName: string;
  fromUtc: string;
  toUtc: string;
  metrics: OeeMetricsDto;
}

export interface LineOeeReportDto {
  productionLineId: number;
  productionLineCode: string;
  productionLineName: string;
  fromUtc: string;
  toUtc: string;
  aggregatedMetrics: OeeMetricsDto;
  machines: MachineOeeReportDto[];
}

export interface WorkOrderOeeReportDto {
  workOrderId: number;
  orderNumber: string;
  machineId: number;
  machineCode: string;
  productName: string;
  targetQuantity: number;
  producedQuantity: number;
  scrapQuantity: number;
  completionPercentage: number;
  metrics: OeeMetricsDto;
}

export interface ShiftOeeBreakdownDto {
  shiftId: number;
  shiftCode: string;
  shiftName: string;
  date: string;
  windowStartUtc: string;
  windowEndUtc: string;
  metrics: OeeMetricsDto;
  downtimeEventCount: number;
}

// Dashboard

export interface MachineStatusCountsDto {
  running: number;
  idle: number;
  down: number;
  maintenance: number;
  total: number;
}

export interface DowntimeParetoItemDto {
  reasonName: string;
  eventCount: number;
  totalDurationSeconds: number;
  percentage: number;
}

export interface DashboardSummaryDto {
  machineCounts: MachineStatusCountsDto;
  activeAlertsCount: number;
  criticalAlertsCount: number;
  openDowntimesCount: number;
  averageOeePercent: number;
  averageAvailabilityPercent: number;
  averagePerformancePercent: number;
  averageQualityPercent: number;
  topDowntimeReasons: DowntimeParetoItemDto[];
  generatedAtUtc: string;
}

// Simulator

export interface SimulatorTriggerRequest {
  machineId: number;
  scenario: SimulatorScenario | string;
  durationSeconds?: number;
}

export interface SimulatorCommandDto {
  machineId: number;
  machineCode: string;
  scenario: string;
  durationSeconds: number;
  issuedAtUtc: string;
}
