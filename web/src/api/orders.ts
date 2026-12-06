import { apiRequest, toQuery } from './client'
import type {
  CancelOrderResponse,
  CreateOrderRequest,
  CreateOrderResponse,
  DecideSampleRequest,
  OrderListFilters,
  OrderQuoteResponse,
  OrderResponse,
  OrderPageResponse,
  OrderTrackingResponse,
} from '../types/api'

const moneyFormatter = new Intl.NumberFormat('en-NG', {
  style: 'currency',
  currency: 'NGN',
  maximumFractionDigits: 0,
})

export function formatMoney(value: number): string {
  return moneyFormatter.format(value)
}

export function formatDateTime(value: string): string {
  return new Date(value).toLocaleString()
}

export function newIdempotencyKey(): string {
  return crypto.randomUUID()
}

export async function createOrder(request: CreateOrderRequest, idempotencyKey: string): Promise<CreateOrderResponse> {
  return apiRequest<CreateOrderResponse>('/api/v1/orders', {
    method: 'POST',
    headers: { 'Idempotency-Key': idempotencyKey },
    body: JSON.stringify(request),
  })
}

export async function getOrderQuote(
  pickupSiteId: string,
  dropoffSiteId: string,
  signal?: AbortSignal,
): Promise<OrderQuoteResponse> {
  const query = toQuery({ pickupSiteId, dropoffSiteId })
  return apiRequest<OrderQuoteResponse>(`/api/v1/orders/quote${query}`, { signal })
}

export async function listOrders(filters: OrderListFilters): Promise<OrderPageResponse> {
  const query = toQuery({
    page: filters.page,
    pageSize: filters.pageSize,
    status: filters.status || undefined,
    from: filters.from || undefined,
    to: filters.to || undefined,
  })

  return apiRequest<OrderPageResponse>(`/api/v1/orders${query}`)
}

export async function getOrder(id: string): Promise<OrderResponse> {
  return apiRequest<OrderResponse>(`/api/v1/orders/${encodeURIComponent(id)}`)
}

export async function getOrderTracking(id: string): Promise<OrderTrackingResponse> {
  return apiRequest<OrderTrackingResponse>(`/api/v1/orders/${encodeURIComponent(id)}/tracking`)
}

export async function cancelOrder(id: string): Promise<CancelOrderResponse> {
  return apiRequest<CancelOrderResponse>(`/api/v1/orders/${encodeURIComponent(id)}/cancel`, {
    method: 'POST',
  })
}

export async function decideSample(id: string, request: DecideSampleRequest): Promise<OrderResponse> {
  return apiRequest<OrderResponse>(`/api/v1/orders/${encodeURIComponent(id)}/sample-decision`, {
    method: 'POST',
    body: JSON.stringify(request),
  })
}

export function canShowRiderPhone(order: Pick<OrderResponse, 'riderPhoneNumber'>): boolean {
  return typeof order.riderPhoneNumber === 'string' && order.riderPhoneNumber.trim().length > 0
}

export function isActiveOrderStatus(status: OrderResponse['status']): boolean {
  return !['delivered', 'cancelled'].includes(status)
}

export function validateDecisionReason(
  decision: DecideSampleRequest['decision'],
  reason: string,
): string | null {
  const trimmed = reason.trim()

  if (trimmed.length > 256) {
    return 'The reason must be 256 characters or fewer.'
  }

  if (decision === 'rejected' && trimmed.length === 0) {
    return 'Give a reason before rejecting the sample.'
  }

  return null
}
