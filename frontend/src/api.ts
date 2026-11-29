export interface Product { id: number; name: string; code: string | null; stock: number; minimumStock: number; salePrice: number; purchaseCost: number; isActive: boolean }
export interface Sale { id: number; number: string; total: number; change: number; createdAtUtc: string; paymentMethod: number; cancelledAtUtc?: string | null; cancellationReason?: string | null; items: { productName: string; quantity: number; lineTotal: number }[] }
export interface Expense { id: number; description: string; category: string; amount: number; createdAtUtc: string }
export interface Movement { id: number; productName: string; quantityChange: number; reason: string; createdAtUtc: string }
export class ApiError extends Error {
  constructor(message: string, public readonly status: number) { super(message); }
}
export async function api<T>(path: string, method = 'GET', payload?: unknown): Promise<T> {
  const response = await fetch('/api/' + path, {
    method, cache: 'no-store', signal: AbortSignal.timeout(9000),
    ...(payload === undefined ? {} : { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) }),
  });
  if (!response.ok) {
    const error = await response.json().catch(() => null);
    throw new ApiError(error?.message ?? error?.detail ?? 'No se pudo completar la operación.', response.status);
  }
  return (response.status === 204 ? undefined : await response.json()) as T;
}
