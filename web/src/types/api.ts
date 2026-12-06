export type OrderStatus =
  | 'pending'
  | 'offered'
  | 'accepted'
  | 'picked_up'
  | 'in_transit'
  | 'delivered'
  | 'delivery_failed'
  | 'cancel_requested'
  | 'cancelled'
  | 'sla_breached'

export type Priority = 'stat' | 'urgent' | 'routine'
export type SampleType = 'blood' | 'lab_sample' | 'other'
export type SiteType = 'hospital' | 'lab' | 'blood_bank'
export type SampleDecision = 'pending' | 'accepted' | 'rejected'

export interface ApiErrorBody {
  code: string
  message: string
  details?: unknown
}

export interface PageResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface NotificationPageResponse extends PageResponse<NotificationResponse> {
  unreadCount: number
}

export interface SignupRequest {
  hospitalName: string
  email: string
  password: string
}

export interface SignupResponse {
  id: string
  name: string
  ownerEmail: string
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RefreshRequest {
  refreshToken: string
}

export interface LogoutRequest {
  refreshToken: string
  idToken?: string
}

export interface AuthTokensResponse {
  accessToken: string
  refreshToken: string
  idToken: string
  expiresIn: number
}

export interface SiteSummary {
  id: string
  name: string
  type: SiteType
  address: string
  latitude: number
  longitude: number
}

export interface HospitalSiteResponse extends SiteSummary {
  nextLocationChangeAt: string | null
}

export interface SaveHospitalSiteRequest {
  name: string
  address: string
  latitude: number
  longitude: number
}

export interface CreateOrderRequest {
  pickupSiteId: string
  dropoffSiteId: string
  priority: Priority
  sampleType: SampleType
}

export interface CreateOrderResponse {
  id: string
  status: OrderStatus
  priority: Priority
  sampleType: SampleType
  pickupSiteId: string
  dropoffSiteId: string
  price: number
  deadlineAt: string
  version: number
  createdAt: string
}

export interface OrderPriorityQuote {
  priority: Priority
  multiplier: number
  price: number
  deadlineMinutes: number
}

export interface OrderQuoteResponse {
  distanceKm: number
  baseFeeNgn: number
  distanceFeeNgn: number
  options: OrderPriorityQuote[]
}

export interface OrderResponse {
  id: string
  status: OrderStatus
  priority: Priority
  sampleType: SampleType
  pickupSite: SiteSummary
  dropoffSite: SiteSummary
  price: number
  deadlineAt: string
  acceptedAt: string | null
  pickedUpAt: string | null
  inTransitAt: string | null
  completedAt: string | null
  assignedRiderId: string | null
  version: number
  createdAt: string
  updatedAt: string
  riderPhoneNumber?: string | null
  riderDisplayName?: string | null
  latestTemperatureC?: number | null
  isFlagged?: boolean
  flaggedAt?: string | null
  sampleDecision?: SampleDecision
  sampleDecisionAt?: string | null
  sampleDecisionReason?: string | null
}

export type OrderPageResponse = PageResponse<OrderResponse>
export type SitePageResponse = PageResponse<SiteSummary>

export interface OrderListFilters {
  page: number
  pageSize: number
  status?: OrderStatus | ''
  from?: string
  to?: string
}

export interface CancelOrderResponse {
  id: string
  status: OrderStatus
  fee: number
  ruleVersion: number | null
  version: number
  updatedAt: string
}

export interface RouteCoordinate {
  latitude: number
  longitude: number
}

export interface RouteResponse {
  geometry: RouteCoordinate[]
  distanceMeters: number
  durationSeconds: number
  attribution: string
}

export interface TrackingPoint {
  latitude: number
  longitude: number
  updatedAt: string
}

export interface OrderTrackingResponse {
  orderId: string
  riderId: string | null
  location: TrackingPoint | null
}

export interface DecideSampleRequest {
  decision: Exclude<SampleDecision, 'pending'>
  reason: string | null
}

export interface NotificationResponse {
  id: string
  title: string
  body: string
  orderId: string | null
  offerId: string | null
  isRead: boolean
  createdAt: string
  readAt: string | null
}
