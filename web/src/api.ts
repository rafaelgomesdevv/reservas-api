export interface Restaurant {
  id: number;
  name: string;
  timeZoneId: string;
  opensAt: string;
  closesAt: string;
}

export interface Table {
  id: number;
  number: number;
  capacity: number;
}

export interface Customer {
  id: number;
  name: string;
  email: string;
  phone: string | null;
}

export interface Reservation {
  id: number;
  tableNumber: number;
  customerName: string;
  startsAt: string;
  endsAt: string;
  partySize: number;
  status: 'Confirmed' | 'Cancelled';
}

export interface Session {
  accessToken: string;
  role: 'Customer' | 'Staff' | 'Admin';
  restaurantId: number | null;
}

export class ApiError extends Error {
  constructor(readonly status: number) {
    super(`The API answered ${status}`);
  }
}

const storageKey = 'session';

// Session storage: signing in again is needed after closing the tab, not after reloading it.
export function loadSession(): Session | null {
  const saved = sessionStorage.getItem(storageKey);
  return saved ? (JSON.parse(saved) as Session) : null;
}

export function saveSession(session: Session | null): void {
  if (session) sessionStorage.setItem(storageKey, JSON.stringify(session));
  else sessionStorage.removeItem(storageKey);
}

async function request<T>(path: string, body?: unknown, method = body ? 'POST' : 'GET'): Promise<T> {
  const headers = new Headers();
  const token = loadSession()?.accessToken;
  if (token) headers.set('Authorization', `Bearer ${token}`);
  if (body) headers.set('Content-Type', 'application/json');

  const response = await fetch(`/api${path}`, { method, headers, body: body ? JSON.stringify(body) : undefined });
  if (!response.ok) throw new ApiError(response.status);
  return (await response.json()) as T;
}

export const api = {
  isDemo: async () => (await request<{ enabled: boolean }>('/demo')).enabled,
  login: (email: string, password: string) => request<Session>('/auth/login', { email, password }),
  restaurant: (id: number) => request<Restaurant>(`/restaurants/${id}`),
  restaurants: async () => (await request<{ items: Restaurant[] }>('/restaurants?pageSize=100')).items,
  reservations: (restaurantId: number, date: string) =>
    request<Reservation[]>(`/restaurants/${restaurantId}/reservations?${new URLSearchParams({ date })}`),
  freeTables: (restaurantId: number, startsAt: string, partySize: number) =>
    request<Table[]>(
      `/restaurants/${restaurantId}/availability?${new URLSearchParams({ startsAt, partySize: String(partySize) })}`,
    ),
  findCustomer: async (email: string) => (await request<Customer[]>(`/customers?${new URLSearchParams({ email })}`))[0],
  createCustomer: (customer: { name: string; email: string; phone: string | null }) =>
    request<Customer>('/customers', customer),
  reserve: (reservation: { tableId: number; customerId: number; startsAt: string; partySize: number }) =>
    request<Reservation>('/reservations', reservation),
  cancel: (id: number) => request<Reservation>(`/reservations/${id}/cancel`, undefined, 'POST'),
};
