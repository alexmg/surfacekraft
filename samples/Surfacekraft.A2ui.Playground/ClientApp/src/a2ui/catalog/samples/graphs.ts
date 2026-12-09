import type { Sample } from "./types";
import type { ComponentName } from "../definitions";

export const graphsSamples: Partial<Record<ComponentName, Sample>> = {
  GraphView: {
    wide: true,
    components: [
      {
        id: "root",
        component: "GraphView",
        title: "Event-Driven Order Pipeline",
        subtitle: "Core services, message bus, and async workers",
        layout: "layered",
        direction: "LR",
        directed: true,
        interactive: true,
        highlight: "bus",
        height: 360,
        nodes: [
          {
            id: "web",
            label: "Web Client",
            subtitle: "Next.js App",
            group: "Edge",
            shape: "pill",
          },
          {
            id: "api",
            label: "API Gateway",
            subtitle: "Rate limit & auth",
            group: "Edge",
            shape: "pill",
          },
          {
            id: "orders",
            label: "Order Service",
            subtitle: "gRPC · 42ms p95",
            group: "Core",
            shape: "box",
            tone: "positive",
            weight: 1.2,
          },
          {
            id: "inventory",
            label: "Inventory",
            subtitle: "Stock reserve",
            group: "Core",
            shape: "box",
          },
          {
            id: "bus",
            label: "Event Bus",
            subtitle: "Kafka · 18k/s",
            group: "Infra",
            shape: "diamond",
            tone: "info",
            weight: 1.4,
          },
          {
            id: "billing",
            label: "Billing Worker",
            subtitle: "Stripe charges",
            group: "Workers",
            shape: "box",
          },
          {
            id: "notify",
            label: "Notifier",
            subtitle: "Email & webhook",
            group: "Workers",
            shape: "box",
          },
          {
            id: "ledger",
            label: "Audit Ledger",
            subtitle: "PostgreSQL",
            group: "Data",
            shape: "circle",
          },
        ],
        edges: [
          { source: "web", target: "api", label: "HTTPS" },
          { source: "api", target: "orders", label: "POST /orders", weight: 1.5 },
          { source: "orders", target: "inventory", label: "reserve", bidirectional: true },
          { source: "orders", target: "bus", label: "OrderPlaced", weight: 2 },
          { source: "bus", target: "billing", label: "charge", weight: 1.6 },
          { source: "bus", target: "notify", label: "dispatch", style: "dashed" },
          { source: "billing", target: "ledger", label: "append", tone: "positive" },
          { source: "orders", target: "ledger", label: "audit", style: "dotted" },
        ],
      },
    ],
  },
};
