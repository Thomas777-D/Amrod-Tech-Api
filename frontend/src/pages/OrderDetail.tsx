import { useState, useEffect } from "react";
import { api, Order } from "../api";

const STATUS_COLORS: Record<string, string> = {
  Pending: "#f59e0b", Paid: "#3b82f6", Fulfilled: "#10b981", Cancelled: "#ef4444",
};

const TRANSITIONS: Record<string, string[]> = {
  Pending: ["Paid", "Cancelled"],
  Paid:    ["Fulfilled", "Cancelled"],
  Fulfilled: [],
  Cancelled: [],
};

interface Props { orderId: string; onBack: () => void; }

export default function OrderDetail({ orderId, onBack }: Props) {
  const [order, setOrder]     = useState<Order | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError]     = useState("");
  const [updating, setUpdating] = useState(false);
  const [updateError, setUpdateError] = useState("");

  const load = async () => {
    setLoading(true); setError("");
    try {
      const o = await api.orders.get(orderId);
      setOrder(o);
    } catch (e: any) { setError(e.message); }
    finally { setLoading(false); }
  };

  useEffect(() => { load(); }, [orderId]);

  const handleStatusUpdate = async (newStatus: string) => {
    if (!order) return;
    setUpdating(true); setUpdateError("");
    try {
      const idempotencyKey = `ui-${order.id}-${newStatus}-${Date.now()}`;
      const updated = await api.orders.updateStatus(order.id, newStatus, order.rowVersionBase64, idempotencyKey);
      setOrder(updated);
    } catch (e: any) { setUpdateError(e.message); }
    finally { setUpdating(false); }
  };

  if (loading) return <div className="loading-state">Loading order…</div>;
  if (error)   return <div style={{ padding: 32 }}><div className="error-box">{error}</div></div>;
  if (!order)  return null;

  const nextStatuses = TRANSITIONS[order.status] ?? [];

  return (
    <div style={{ padding: 32, maxWidth: 800 }}>
      {/* Back */}
      <button className="btn-ghost" onClick={onBack} style={{ marginBottom: 24, paddingLeft: 0 }}>
        ← Back to Orders
      </button>

      {/* Header */}
      <div style={{ display: "flex", alignItems: "flex-start", justifyContent: "space-between", marginBottom: 28 }}>
        <div>
          <h1 style={{ fontFamily: "var(--font-display)", fontSize: 26, fontWeight: 700,
            color: "var(--text-primary)", margin: "0 0 6px" }}>
            Order Detail
          </h1>
          <div style={{ fontFamily: "var(--font-mono)", fontSize: 13, color: "var(--text-muted)" }}>
            {order.id}
          </div>
        </div>
        <span style={{
          padding: "6px 16px", borderRadius: 20, fontSize: 14, fontWeight: 700,
          background: `${STATUS_COLORS[order.status]}22`,
          color: STATUS_COLORS[order.status],
        }}>{order.status}</span>
      </div>

      {/* Info cards */}
      <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr 1fr", gap: 16, marginBottom: 24 }}>
        {[
          { label: "Customer",    value: order.customerName },
          { label: "Currency",    value: order.currencyCode },
          { label: "Created",     value: new Date(order.createdAt).toLocaleString("en-ZA") },
        ].map(card => (
          <div key={card.label} style={{ background: "var(--surface)", borderRadius: 12,
            padding: "16px 20px", border: "1px solid var(--border)" }}>
            <div style={{ fontSize: 11, color: "var(--text-muted)", textTransform: "uppercase",
              letterSpacing: "0.08em", marginBottom: 6 }}>{card.label}</div>
            <div style={{ fontSize: 15, fontWeight: 600, color: "var(--text-primary)" }}>{card.value}</div>
          </div>
        ))}
      </div>

      {/* Line items */}
      <div className="table-card" style={{ marginBottom: 24 }}>
        <div style={{ padding: "16px 20px", borderBottom: "1px solid var(--border)",
          fontWeight: 600, fontSize: 14, color: "var(--text-primary)" }}>
          Line Items
        </div>
        <table style={{ width: "100%", borderCollapse: "collapse" }}>
          <thead>
            <tr style={{ borderBottom: "1px solid var(--border)" }}>
              {["SKU", "Qty", "Unit Price", "Line Total"].map(h => (
                <th key={h} style={{ padding: "10px 16px", textAlign: "left", fontSize: 12,
                  fontWeight: 600, color: "var(--text-muted)", letterSpacing: "0.06em",
                  textTransform: "uppercase" }}>{h}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {order.lineItems.map(li => (
              <tr key={li.id} style={{ borderBottom: "1px solid var(--border-subtle)" }}>
                <td style={{ padding: "12px 16px", fontFamily: "var(--font-mono)", fontSize: 13,
                  color: "var(--text-primary)" }}>{li.productSku}</td>
                <td style={{ padding: "12px 16px", color: "var(--text-secondary)" }}>{li.quantity}</td>
                <td style={{ padding: "12px 16px", fontFamily: "var(--font-mono)", fontSize: 13 }}>
                  {li.unitPrice.toLocaleString("en-ZA", { minimumFractionDigits: 2 })}
                </td>
                <td style={{ padding: "12px 16px", fontFamily: "var(--font-mono)", fontSize: 13,
                  fontWeight: 600, color: "var(--text-primary)" }}>
                  {li.lineTotal.toLocaleString("en-ZA", { minimumFractionDigits: 2 })}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        <div style={{ padding: "14px 20px", borderTop: "1px solid var(--border)",
          display: "flex", justifyContent: "flex-end", alignItems: "center", gap: 16 }}>
          <span style={{ fontSize: 13, color: "var(--text-muted)" }}>Total</span>
          <span style={{ fontFamily: "var(--font-mono)", fontSize: 20, fontWeight: 700,
            color: "var(--text-primary)" }}>
            {order.totalAmount.toLocaleString("en-ZA", { minimumFractionDigits: 2 })} {order.currencyCode}
          </span>
        </div>
      </div>

      {/* Status update */}
      {nextStatuses.length > 0 && (
        <div style={{ background: "var(--surface)", borderRadius: 12, padding: "20px 24px",
          border: "1px solid var(--border)" }}>
          <div style={{ fontSize: 14, fontWeight: 600, color: "var(--text-primary)", marginBottom: 12 }}>
            Update Status
          </div>
          {updateError && <div className="error-box" style={{ marginBottom: 12 }}>{updateError}</div>}
          <div style={{ display: "flex", gap: 10 }}>
            {nextStatuses.map(s => (
              <button key={s} className="btn-primary" onClick={() => handleStatusUpdate(s)}
                disabled={updating} style={{
                  background: STATUS_COLORS[s],
                  boxShadow: `0 4px 12px ${STATUS_COLORS[s]}44`,
                }}>
                {updating ? "Updating…" : `→ ${s}`}
              </button>
            ))}
          </div>
        </div>
      )}

      {nextStatuses.length === 0 && (
        <div style={{ background: "var(--surface)", borderRadius: 12, padding: "16px 24px",
          border: "1px solid var(--border)", fontSize: 14, color: "var(--text-muted)" }}>
          This order is in a final state and cannot be updated further.
        </div>
      )}
    </div>
  );
}
