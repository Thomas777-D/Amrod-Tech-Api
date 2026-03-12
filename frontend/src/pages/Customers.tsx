import { useState, useEffect, useCallback } from "react";
import { api, Customer, Order } from "../api";

const COUNTRY_NAMES: Record<string, string> = {
  ZA:"South Africa", NA:"Namibia", LS:"Lesotho", SZ:"Eswatini",
  BW:"Botswana", ZW:"Zimbabwe", MZ:"Mozambique", ZM:"Zambia",
  TZ:"Tanzania", AO:"Angola", CD:"DR Congo", MG:"Madagascar",
  MW:"Malawi", MU:"Mauritius", SC:"Seychelles", UG:"Uganda",
};

const SADC_COUNTRIES = Object.keys(COUNTRY_NAMES);

export default function Customers() {
  const [customers, setCustomers] = useState<Customer[]>([]);
  const [total, setTotal]         = useState(0);
  const [page, setPage]           = useState(1);
  const [search, setSearch]       = useState("");
  const [searchInput, setSearchInput] = useState("");
  const [loading, setLoading]     = useState(true);
  const [error, setError]         = useState("");
  const [showCreate, setShowCreate] = useState(false);
  const [selectedCustomer, setSelectedCustomer] = useState<Customer | null>(null);

  const load = useCallback(async () => {
    setLoading(true); setError("");
    try {
      const res = await api.customers.list(search || undefined, page, 15);
      setCustomers(res.items); setTotal(res.totalCount);
    } catch (e: any) { setError(e.message); }
    finally { setLoading(false); }
  }, [search, page]);

  useEffect(() => { load(); }, [load]);

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    setSearch(searchInput);
    setPage(1);
  };

  const totalPages = Math.ceil(total / 15);

  return (
    <div style={{ padding: 32, flex: 1 }}>
      {/* Header */}
      <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", marginBottom: 28 }}>
        <div>
          <h1 style={{ fontFamily: "var(--font-display)", fontSize: 28, fontWeight: 700,
            color: "var(--text-primary)", margin: 0 }}>Customers</h1>
          <p style={{ color: "var(--text-muted)", fontSize: 14, margin: "4px 0 0" }}>
            {total.toLocaleString()} customers across AMROD
          </p>
        </div>
        <button className="btn-primary" onClick={() => setShowCreate(true)}>+ New Customer</button>
      </div>

      {/* Search */}
      <form onSubmit={handleSearch} style={{ display: "flex", gap: 10, marginBottom: 20 }}>
        <input
          className="form-input"
          style={{ maxWidth: 320 }}
          placeholder="Search by name or email…"
          value={searchInput}
          onChange={e => setSearchInput(e.target.value)}
        />
        <button type="submit" className="btn-primary">Search</button>
        {search && (
          <button type="button" className="btn-ghost" onClick={() => { setSearch(""); setSearchInput(""); setPage(1); }}>
            Clear
          </button>
        )}
      </form>

      {error && <div className="error-box">{error}</div>}

      {loading ? (
        <div className="loading-state">Loading customers…</div>
      ) : (
        <>
          <div className="table-card">
            <table style={{ width: "100%", borderCollapse: "collapse" }}>
              <thead>
                <tr style={{ borderBottom: "1px solid var(--border)" }}>
                  {["Name", "Email", "Country", "Joined", ""].map(h => (
                    <th key={h} style={{ padding: "12px 16px", textAlign: "left", fontSize: 12,
                      fontWeight: 600, color: "var(--text-muted)", letterSpacing: "0.06em",
                      textTransform: "uppercase" }}>{h}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {customers.map(c => (
                  <tr key={c.id} style={{ borderBottom: "1px solid var(--border-subtle)" }}
                    onMouseEnter={e => (e.currentTarget.style.background = "var(--hover)")}
                    onMouseLeave={e => (e.currentTarget.style.background = "transparent")}>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
                        <div style={{
                          width: 34, height: 34, borderRadius: "50%",
                          background: `hsl(${c.name.charCodeAt(0) * 15}, 60%, 35%)`,
                          display: "flex", alignItems: "center", justifyContent: "center",
                          fontSize: 13, fontWeight: 700, color: "#fff", flexShrink: 0,
                        }}>{c.name[0].toUpperCase()}</div>
                        <div>
                          <div style={{ fontWeight: 500, color: "var(--text-primary)", fontSize: 14 }}>{c.name}</div>
                          <div style={{ fontSize: 11, color: "var(--text-muted)", fontFamily: "var(--font-mono)" }}>
                            {c.id.slice(0, 8)}…
                          </div>
                        </div>
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px", fontSize: 14, color: "var(--text-secondary)" }}>{c.email}</td>
                    <td style={{ padding: "14px 16px" }}>
                      <div style={{ display: "flex", alignItems: "center", gap: 6 }}>
                        <span className="currency-badge">{c.countryCode}</span>
                        <span style={{ fontSize: 13, color: "var(--text-muted)" }}>
                          {COUNTRY_NAMES[c.countryCode] ?? c.countryCode}
                        </span>
                      </div>
                    </td>
                    <td style={{ padding: "14px 16px", fontSize: 13, color: "var(--text-muted)" }}>
                      {new Date(c.createdAt).toLocaleDateString("en-ZA")}
                    </td>
                    <td style={{ padding: "14px 16px" }}>
                      <button className="btn-ghost" onClick={() => setSelectedCustomer(c)}>View</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {customers.length === 0 && (
              <div style={{ padding: 40, textAlign: "center", color: "var(--text-muted)" }}>
                No customers found
              </div>
            )}
          </div>

          {totalPages > 1 && (
            <div style={{ display: "flex", alignItems: "center", gap: 12, marginTop: 20, justifyContent: "flex-end" }}>
              <button className="btn-ghost" disabled={page === 1} onClick={() => setPage(p => p - 1)}>← Prev</button>
              <span style={{ fontSize: 13, color: "var(--text-muted)" }}>Page {page} of {totalPages}</span>
              <button className="btn-ghost" disabled={page === totalPages} onClick={() => setPage(p => p + 1)}>Next →</button>
            </div>
          )}
        </>
      )}

      {selectedCustomer && (
        <CustomerDetailModal
          customer={selectedCustomer}
          onClose={() => setSelectedCustomer(null)}
        />
      )}

      {showCreate && (
        <CreateCustomerModal
          onClose={() => setShowCreate(false)}
          onCreated={() => { setShowCreate(false); load(); }}
        />
      )}
    </div>
  );
}

function CreateCustomerModal({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const [name, setName]           = useState("");
  const [email, setEmail]         = useState("");
  const [countryCode, setCountry] = useState("");
  const [saving, setSaving]       = useState(false);
  const [error, setError]         = useState("");

  const handleSubmit = async () => {
    if (!name || !email || !countryCode) { setError("All fields are required"); return; }
    setSaving(true); setError("");
    try {
      await api.customers.create({ name, email, countryCode });
      onCreated();
    } catch (e: any) { setError(e.message); setSaving(false); }
  };

  return (
    <div style={{ position: "fixed", inset: 0, background: "rgba(0,0,0,0.6)", display: "flex",
      alignItems: "center", justifyContent: "center", zIndex: 100 }}
      onClick={e => e.target === e.currentTarget && onClose()}>
      <div style={{ background: "var(--surface)", borderRadius: 16, padding: 32, width: 400,
        border: "1px solid var(--border)", boxShadow: "0 24px 64px rgba(0,0,0,0.4)" }}>
        <h2 style={{ fontFamily: "var(--font-display)", fontSize: 22, fontWeight: 700,
          color: "var(--text-primary)", margin: "0 0 24px" }}>New Customer</h2>

        {error && <div className="error-box" style={{ marginBottom: 16 }}>{error}</div>}

        <div className="form-group">
          <label className="form-label">Full Name</label>
          <input className="form-input" value={name} onChange={e => setName(e.target.value)} placeholder="amrod Corp" />
        </div>
        <div className="form-group">
          <label className="form-label">Email</label>
          <input className="form-input" type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="hello@amrod.co.za" />
        </div>
        <div className="form-group">
          <label className="form-label">SADC Country</label>
          <select className="form-input" value={countryCode} onChange={e => setCountry(e.target.value)}>
            <option value="">Select country…</option>
            {SADC_COUNTRIES.map(c => (
              <option key={c} value={c}>{COUNTRY_NAMES[c]} ({c})</option>
            ))}
          </select>
        </div>

        <div style={{ display: "flex", gap: 12, justifyContent: "flex-end", marginTop: 8 }}>
          <button className="btn-ghost" onClick={onClose}>Cancel</button>
          <button className="btn-primary" onClick={handleSubmit} disabled={saving}>
            {saving ? "Creating…" : "Create Customer"}
          </button>
        </div>
      </div>
    </div>
  );
}

function CustomerDetailModal({ customer, onClose }: { customer: Customer; onClose: () => void }) {
  const [orders, setOrders] = useState<Order[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    api.orders.list({ customerId: customer.id, page: 1, pageSize: 50 })
      .then(r => setOrders(r.items))
      .catch(() => setOrders([]))
      .finally(() => setLoading(false));
  }, [customer.id]);

  const STATUS_COLORS: Record<string, string> = {
    Pending: "#f59e0b", Paid: "#3b82f6", Fulfilled: "#10b981", Cancelled: "#ef4444"
  };

  return (
    <div style={{ position: "fixed", inset: 0, background: "rgba(0,0,0,0.6)", display: "flex",
      alignItems: "center", justifyContent: "center", zIndex: 100 }}
      onClick={e => e.target === e.currentTarget && onClose()}>
      <div style={{ background: "var(--surface)", borderRadius: 16, padding: 32, width: 560,
        maxHeight: "80vh", overflowY: "auto", border: "1px solid var(--border)",
        boxShadow: "0 24px 64px rgba(0,0,0,0.4)" }}>

        {/* Header */}
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", marginBottom: 24 }}>
          <div style={{ display: "flex", alignItems: "center", gap: 14 }}>
            <div style={{
              width: 48, height: 48, borderRadius: "50%",
              background: `hsl(${customer.name.charCodeAt(0) * 15}, 60%, 35%)`,
              display: "flex", alignItems: "center", justifyContent: "center",
              fontSize: 18, fontWeight: 700, color: "#fff"
            }}>{customer.name[0].toUpperCase()}</div>
            <div>
              <h2 style={{ fontFamily: "var(--font-display)", fontSize: 20, fontWeight: 700,
                color: "var(--text-primary)", margin: 0 }}>{customer.name}</h2>
              <p style={{ color: "var(--text-muted)", fontSize: 13, margin: "2px 0 0" }}>{customer.email}</p>
            </div>
          </div>
          <button className="btn-ghost" onClick={onClose}>✕</button>
        </div>

        {/* Info */}
        <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 12, marginBottom: 24 }}>
          {[
            ["Customer ID", customer.id.slice(0, 16) + "…"],
            ["Country", `${customer.countryCode} — ${COUNTRY_NAMES[customer.countryCode] ?? customer.countryCode}`],
            ["Joined", new Date(customer.createdAt).toLocaleDateString("en-ZA")],
            ["Total Orders", loading ? "…" : orders.length.toString()],
          ].map(([label, value]) => (
            <div key={label} style={{ background: "var(--bg)", borderRadius: 8, padding: "10px 14px",
              border: "1px solid var(--border-subtle)" }}>
              <div style={{ fontSize: 11, color: "var(--text-muted)", textTransform: "uppercase",
                letterSpacing: "0.06em", marginBottom: 4 }}>{label}</div>
              <div style={{ fontSize: 13, color: "var(--text-primary)", fontFamily: "var(--font-mono)" }}>{value}</div>
            </div>
          ))}
        </div>

        {/* Orders */}
        <h3 style={{ fontSize: 13, fontWeight: 600, color: "var(--text-muted)", textTransform: "uppercase",
          letterSpacing: "0.06em", margin: "0 0 12px" }}>Recent Orders</h3>

        {loading ? (
          <div style={{ color: "var(--text-muted)", fontSize: 13 }}>Loading orders…</div>
        ) : orders.length === 0 ? (
          <div style={{ color: "var(--text-muted)", fontSize: 13 }}>No orders found for this customer.</div>
        ) : (
          <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
            {orders.slice(0, 10).map(o => (
              <div key={o.id} style={{ display: "flex", justifyContent: "space-between",
                alignItems: "center", padding: "10px 14px", background: "var(--bg)",
                borderRadius: 8, border: "1px solid var(--border-subtle)" }}>
                <div>
                  <div style={{ fontSize: 12, fontFamily: "var(--font-mono)", color: "var(--text-muted)" }}>
                    {o.id.slice(0, 12)}…
                  </div>
                  <div style={{ fontSize: 13, color: "var(--text-secondary)", marginTop: 2 }}>
                    {o.currencyCode} {o.totalAmount.toLocaleString()}
                  </div>
                </div>
                <span style={{ fontSize: 11, fontWeight: 600, padding: "3px 10px", borderRadius: 20,
                  background: STATUS_COLORS[o.status] + "22", color: STATUS_COLORS[o.status] }}>
                  {o.status}
                </span>
              </div>
            ))}
            {orders.length > 10 && (
              <div style={{ fontSize: 12, color: "var(--text-muted)", textAlign: "center" }}>
                + {orders.length - 10} more orders
              </div>
            )}
          </div>
        )}
      </div>
    </div>
  );
}
