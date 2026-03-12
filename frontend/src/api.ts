const BASE_URL = "";
const TOKEN = "mock-admin";

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const res = await fetch(`${BASE_URL}${path}`, {
    ...options,
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${TOKEN}`,
      ...options?.headers,
    },
  });
  if (!res.ok) {
    const err = await res.json().catch(() => ({ detail: res.statusText }));
    throw new Error(err.detail ?? `HTTP ${res.status}`);
  }
  return res.json();
}

// ── Types ──────────────────────────────────────────────────────────────────

export interface Customer {
  id: string;
  name: string;
  email: string;
  countryCode: string;
  createdAt: string;
}

export interface CustomerList {
  items: Customer[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface LineItem {
  id: string;
  productSku: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

export interface Order {
  id: string;
  customerId: string;
  customerName: string;
  status: string;
  currencyCode: string;
  totalAmount: number;
  createdAt: string;
  rowVersionBase64: string;
  lineItems: LineItem[];
}

export interface OrderList {
  items: Order[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface CurrencySummary {
  currencyCode: string;
  totalOriginalAmount: number;
  totalInZar: number;
  orderCount: number;
  exchangeRateUsed: number;
}

export interface ZarReport {
  grandTotalZar: number;
  perCurrencySummary: CurrencySummary[];
}

// ── Customer endpoints ─────────────────────────────────────────────────────

export const api = {
  customers: {
    list: (search?: string, page = 1, pageSize = 20) => {
      const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
      if (search) params.set("search", search);
      return request<CustomerList>(`/api/customers?${params}`);
    },
    get: (id: string) => request<Customer>(`/api/customers/${id}`),
    create: (body: { name: string; email: string; countryCode: string }) =>
      request<Customer>("/api/customers", { method: "POST", body: JSON.stringify(body) }),
  },

  orders: {
    list: (params: { customerId?: string; status?: string; page?: number; pageSize?: number; sort?: string }) => {
      const p = new URLSearchParams();
      if (params.customerId) p.set("customerId", params.customerId);
      if (params.status)     p.set("status", params.status);
      if (params.page)       p.set("page", String(params.page));
      if (params.pageSize)   p.set("pageSize", String(params.pageSize ?? 20));
      if (params.sort)       p.set("sort", params.sort);
      return request<OrderList>(`/api/orders?${p}`);
    },
    get: (id: string) => request<Order>(`/api/orders/${id}`),
    create: (body: { customerId: string; currencyCode: string; lineItems: { productSku: string; quantity: number; unitPrice: number }[] }) =>
      request<Order>("/api/orders", { method: "POST", body: JSON.stringify(body) }),
    updateStatus: (id: string, status: string, etag: string, idempotencyKey: string) =>
      request<Order>(`/api/orders/${id}/status`, {
        method: "PUT",
        body: JSON.stringify({ status }),
        headers: {
          "Idempotency-Key": idempotencyKey,
          "If-Match": `"${etag}"`,
        },
      }),
  },

  reports: {
    zar: () => request<ZarReport>("/api/reports/orders/zar"),
  },
};
