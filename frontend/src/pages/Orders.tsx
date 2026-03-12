import { useState, useEffect, useCallback } from "react";
import { api, Order, Customer } from "../api";

const STATUSES = ["", "Pending", "Paid", "Fulfilled", "Cancelled"];
const STATUS_COLORS: Record<string, string> = {
  Pending:   "#f59e0b",
  Paid:      "#3b82f6",
  Fulfilled: "#10b981",
  Cancelled: "#ef4444",
};

const SADC_COUNTRIES: Record<string, string[]> = {
  ZA: ["ZAR"], NA: ["NAD","ZAR"], LS: ["LSL","ZAR"], SZ: ["SZL","ZAR"],
  BW: ["BWP"], ZW: ["ZWL","USD","ZAR"], MZ: ["MZN","USD"], ZM: ["ZMW"],
  TZ: ["TZS"], AO: ["AOA"], CD: ["CDF","USD"], MG: ["MGA"],
  MW: ["MWK"], MU: ["MUR"], SC: ["SCR"], UG: ["UGX"],
};

interface Props { onViewOrder: (id: string) => void; }

export default function Orders({ onViewOrder }: Props) {
  const [orders, setOrders]           = useState<Order[]>([]);
  const [total, setTotal]             = useState(0);
  const [page, setPage]               = useState(1);
  const [status, setStatus]           = useState("");
  const [loading, setLoading]         = useState(true);
  const [error, setError]             = useState("");
  const [showCreate, setShowCreate]   = useState(false);

  const load = useCallback(async () => {
    setLoading(true); setError("");
    try {
      const res = await api.orders.list({ status: status || undefined, page, pageSize: 15 });
      setOrders(res.items); setTotal(res.totalCount);
    } catch (e: any) { setError(e.message); }
    finally { setLoading(false); }
  }, [status, page]);

  useEffect(() => { load(); }, [load]);

  const totalPages = Math.ceil(total / 15);

  return (
    <div style={{ padding: 32, flex: 1 }}>
      {/* Header */}
      <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 28 }}>
        <div>
          <h1 style={{ fontFamily: "var(--font-display)", fontSize: 28, fontWeight: 700, color: "var(--text-primary)", margin: 0 }}>
            Orders
          </h1>
          <p style={{ color: "var(--text-muted)", fontSize: 14, margin: "4px 0 0" }}>
            {total.toLocaleString()} total orders across AMROD
          </p>
        </div>
        <button className="btn-primary" onClick={() => setShowCreate(true)}>+ New Order</button>
      </div>

      {/* Filters */}
      <div style={{ display: "flex", gap: 12, marginBottom: 20 }}>
        {STATUSES.map(s => (
          <button key={s} onClick={() => { setStatus(s); setPage(1); }} style={{
            padding: "6px 16px",
            borderRadius: 20,
            border: "1px solid",
            borderColor: status === s ? "var(--accent)" : "var(--border)",
            background: status === s ? "var(--accent-subtle)" : "transparent",
            color: status === s ? "var(--accent)" : "var(--text-secondary)",
            fontSize: 13,
            fontFamily: "var(--font-body)",
            cursor: "pointer",
            fontWeight: status === s ? 600 : 400,
            transition: "all 0.15s",
          }}>
            {s || "All"}
          </button>
        ))}
      </div>

      {/* Table */}
      {error && <div className="error-box">{error}</div>}
      {loading ? (
        <div className="loading-state">Loading orders…</div>
      ) : (
        <>
          <div className="table-card">
            <table style={{ width: "100%", borderCollapse: "collapse" }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--border)" }}>
                  {["Customer", "Currency", "Total", "Status", "Created", ""].map(h => (
                    <th key={h} style={{ padding: "12px 16px", textAlign: "left", fontSize: 12,
                      fontWeight: 600, color: "var(--text-muted)", letterSpacing: "0.06em",
                      textTransform: "uppercase", whiteSpace: "nowrap" }}>{h}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {orders.map(o => (
                  <tr key={o.id} style={{ borderBottom: "1px solid var(--border-subtle)" }}
                    onMouseEnter={e => (e.currentTarget.style.background = "var(--hover)")}
                    onMouseLeave={e => (e.currentTarget.style.background = "transparent")}>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ fontWeight: 500, color: "var(--text-primary)", fontSize: 14 }}>{o.customerName}</div>
                      <div style={{ fontSize: 12, color: "var(--text-muted)", fontFamily: "var(--font-mono)" }}>
                        {o.id.slice(0, 8)}…
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span className="currency-badge">{o.currencyCode}</span>
                    </td>
                    <td style={{ padding: "14px 16px", fontFamily: "var(--font-mono)", fontSize: 14,
                      color: "var(--text-primary)", fontWeight: 600 }}>
                      {o.totalAmount.toLocaleString("en-ZA", { minimumFractionDigits: 2 })}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <span style={{
                        padding: "3px 10px", borderRadius: 12, fontSize: 12, fontWeight: 600,
                        background: `${STATUS_COLORS[o.status]}22`,
                        color: STATUS_COLORS[o.status] ?? "var(--text-secondary)",
                      }}>{o.status}</span>
                    </td>
                    <td style={{ padding: "14px 16px", fontSize: 13, color: "var(--text-muted)" }}>
                      {new Date(o.createdAt).toLocaleDateString("en-ZA")}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <button onClick={() => onViewOrder(o.id)} className="btn-ghost">View →</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {orders.length === 0 && (
              <div style={{ padding: 40, textAlign: "center", color: "var(--text-muted)" }}>
                No orders found
              </div>
            )}
          </div>

          {/* Pagination */}
          {totalPages > 1 && (
            <div style={{ display: "flex", alignItems: "center", gap: 12, marginTop: 20, justifyContent: "flex-end" }}>
              <button className="btn-ghost" disabled={page === 1} onClick={() => setPage(p => p - 1)}>← Prev</button>
              <span style={{ fontSize: 13, color: "var(--text-muted)" }}>Page {page} of {totalPages}</span>
              <button className="btn-ghost" disabled={page === totalPages} onClick={() => setPage(p => p + 1)}>Next →</button>
            </div>
          )}
        </>
      )}

      {showCreate && <CreateOrderModal onClose={() => setShowCreate(false)} onCreated={() => { setShowCreate(false); load(); }} />}
    </div>
  );
}

function CreateOrderModal({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const [customers, setCustomers]   = useState<Customer[]>([]);
  const [customerId, setCustomerId] = useState("");
  const [currency, setCurrency]     = useState("");
  const [sku, setSku]               = useState("SKU-001");
  const [qty, setQty]               = useState(1);
  const [price, setPrice]           = useState(100);
  const [saving, setSaving]         = useState(false);
  const [error, setError]           = useState("");

  useEffect(() => {
    api.customers.list("", 1, 100).then(r => setCustomers(r.items));
  }, []);

  const selectedCountry = customers.find(c => c.id === customerId)?.countryCode ?? "";
  const availableCurrencies = selectedCountry ? (SADC_COUNTRIES[selectedCountry] ?? []) : [];

  const handleSubmit = async () => {
    if (!customerId || !currency || !sku) { setError("Please fill all fields"); return; }
    setSaving(true); setError("");
    try {
      await api.orders.create({ customerId, currencyCode: currency, lineItems: [{ productSku: sku, quantity: qty, unitPrice: price }] });
      onCreated();
    } catch (e: any) { setError(e.message); setSaving(false); }
  };

  return (
    <div style={{ position: "fixed", inset: 0, background: "rgba(0,0,0,0.6)", display: "flex",
      alignItems: "center", justifyContent: "center", zIndex: 100 }}
      onClick={e => e.target === e.currentTarget && onClose()}>
      <div style={{ background: "var(--surface)", borderRadius: 16, padding: 32, width: 440,
        border: "1px solid var(--border)", boxShadow: "0 24px 64px rgba(0,0,0,0.4)" }}>
        <h2 style={{ fontFamily: "var(--font-display)", fontSize: 22, fontWeight: 700,
          color: "var(--text-primary)", margin: "0 0 24px" }}>New Order</h2>

        {error && <div className="error-box" style={{ marginBottom: 16 }}>{error}</div>}

        <div className="form-group">
          <label className="form-label">Customer</label>
          <select className="form-input" value={customerId} onChange={e => { setCustomerId(e.target.value); setCurrency(""); }}>
            <option value="">Select a customer…</option>
            {customers.map(c => (
              <option key={c.id} value={c.id}>{c.name} ({c.countryCode})</option>
            ))}
          </select>
        </div>

        <div className="form-group">
          <label className="form-label">Currency</label>
          <select className="form-input" value={currency} onChange={e => setCurrency(e.target.value)} disabled={!customerId}>
            <option value="">Select currency…</option>
            {availableCurrencies.map(c => <option key={c} value={c}>{c}</option>)}
          </select>
        </div>

        <div style={{ display: "grid", gridTemplateColumns: "1fr 80px 100px", gap: 12 }}>
          <div className="form-group">
            <label className="form-label">SKU</label>
            <input className="form-input" value={sku} onChange={e => setSku(e.target.value)} />
          </div>
          <div className="form-group">
            <label className="form-label">Qty</label>
            <input className="form-input" type="number" min={1} value={qty} onChange={e => setQty(+e.target.value)} />
          </div>
          <div className="form-group">
            <label className="form-label">Unit Price</label>
            <input className="form-input" type="number" min={0} value={price} onChange={e => setPrice(+e.target.value)} />
          </div>
        </div>

        <div style={{ background: "var(--bg)", borderRadius: 8, padding: "12px 16px", marginBottom: 24,
          fontSize: 13, color: "var(--text-muted)" }}>
          Total: <span style={{ color: "var(--text-primary)", fontWeight: 600, fontFamily: "var(--font-mono)" }}>
            {(qty * price).toLocaleString("en-ZA", { minimumFractionDigits: 2 })} {currency}
          </span>
        </div>

        <div style={{ display: "flex", gap: 12, justifyContent: "flex-end" }}>
          <button className="btn-ghost" onClick={onClose}>Cancel</button>
          <button className="btn-primary" onClick={handleSubmit} disabled={saving}>
            {saving ? "Creating…" : "Create Order"}
          </button>
        </div>
      </div>
    </div>
  );
}
