import { useState } from "react";
import Customers from "./pages/Customers";
import Orders from "./pages/Orders";
import OrderDetail from "./pages/OrderDetail";
import Reports from "./pages/Reports";

type Page = "customers" | "orders" | "order-detail" | "reports";

export default function App() {
  const [page, setPage] = useState<Page>("orders");
  const [selectedOrderId, setSelectedOrderId] = useState<string | null>(null);

  const navigate = (p: Page, orderId?: string) => {
    setPage(p);
    if (orderId) setSelectedOrderId(orderId);
  };

  return (
    <div style={{ display: "flex", minHeight: "100vh", background: "var(--bg)" }}>
      {/* Sidebar */}
      <nav style={{
        width: 220,
        background: "var(--surface)",
        borderRight: "1px solid var(--border)",
        display: "flex",
        flexDirection: "column",
        padding: "0",
        flexShrink: 0,
      }}>
        {/* Logo */}
        <div style={{
          padding: "28px 24px 20px",
          borderBottom: "1px solid var(--border)",
        }}>
          <div style={{
            display: "flex",
            alignItems: "center",
            gap: 10,
            marginBottom: 4,
          }}>
            <div style={{
              width: 32,
              height: 32,
              background: "var(--accent)",
              borderRadius: 8,
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              fontSize: 16,
              fontWeight: 800,
              color: "#000",
              fontFamily: "var(--font-display)",
              flexShrink: 0,
            }}>S</div>
            <span style={{
              fontFamily: "var(--font-display)",
              fontWeight: 700,
              fontSize: 16,
              color: "var(--text-primary)",
              letterSpacing: "-0.3px",
            }}>AMROD</span>
          </div>
          <div style={{
            fontSize: 11,
            color: "var(--text-muted)",
            letterSpacing: "0.08em",
            textTransform: "uppercase",
            paddingLeft: 42,
          }}>Order Management</div>
        </div>

        {/* Nav items */}
        <div style={{ padding: "12px 12px", flex: 1 }}>
          {[
            { id: "orders",    icon: "📦", label: "Orders" },
            { id: "customers", icon: "👥", label: "Customers" },
            { id: "reports",   icon: "📊", label: "ZAR Report" },
          ].map(item => (
            <button
              key={item.id}
              onClick={() => navigate(item.id as Page)}
              style={{
                width: "100%",
                display: "flex",
                alignItems: "center",
                gap: 10,
                padding: "10px 12px",
                borderRadius: 8,
                border: "none",
                cursor: "pointer",
                background: page === item.id ? "var(--accent-subtle)" : "transparent",
                color: page === item.id ? "var(--accent)" : "var(--text-secondary)",
                fontFamily: "var(--font-body)",
                fontSize: 14,
                fontWeight: page === item.id ? 600 : 400,
                textAlign: "left",
                marginBottom: 2,
                transition: "all 0.15s",
              }}
            >
              <span style={{ fontSize: 16 }}>{item.icon}</span>
              {item.label}
            </button>
          ))}
        </div>

        {/* Footer */}
        <div style={{
          padding: "16px 24px",
          borderTop: "1px solid var(--border)",
          fontSize: 11,
          color: "var(--text-muted)",
        }}>
          <div style={{ marginBottom: 2 }}>16 SADC Countries</div>
          <div style={{ color: "var(--accent)", fontWeight: 600 }}>mock-admin</div>
        </div>
      </nav>

      {/* Main content */}
      <main style={{ flex: 1, overflow: "auto", display: "flex", flexDirection: "column" }}>
        {page === "orders" && (
          <Orders onViewOrder={id => navigate("order-detail", id)} />
        )}
        {page === "order-detail" && selectedOrderId && (
          <OrderDetail orderId={selectedOrderId} onBack={() => navigate("orders")} />
        )}
        {page === "customers" && <Customers />}
        {page === "reports" && <Reports />}
      </main>
    </div>
  );
}
