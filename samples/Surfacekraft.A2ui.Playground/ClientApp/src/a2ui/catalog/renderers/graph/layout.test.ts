import { describe, it } from "node:test";
import assert from "node:assert/strict";
import {
  boundaryPoint,
  cleanGraph,
  computeEdgeGeometry,
  computeGraphLayout,
  type GraphDirection,
  type GraphLayoutMode,
} from "./layout";

const SAMPLE_NODES = [
  { id: "web", label: "Web Client", group: "Edge", shape: "pill" },
  { id: "api", label: "API Gateway", group: "Edge", shape: "pill" },
  { id: "orders", label: "Order Service", group: "Core", shape: "box", weight: 1.3 },
  { id: "bus", label: "Event Bus", group: "Infra", shape: "diamond", weight: 1.5 },
  { id: "billing", label: "Billing", group: "Workers", shape: "box" },
  { id: "notify", label: "Notifier", group: "Workers", shape: "circle" },
];

const SAMPLE_EDGES = [
  { source: "web", target: "api", label: "HTTPS" },
  { source: "api", target: "orders", label: "REST" },
  { source: "orders", target: "bus", label: "OrderPlaced" },
  { source: "bus", target: "billing", label: "charge" },
  { source: "bus", target: "notify", label: "email", style: "dashed" },
];

describe("cleanGraph", () => {
  it("tolerates partial streaming payloads, deduplicates ids, and drops dangling edges", () => {
    const cleaned = cleanGraph(
      [
        null,
        "broken",
        { id: "", label: "Missing id" },
        { id: "a" }, // label not streamed yet
        { id: "a", label: "Node A (v1)", group: "Alpha", tone: "invalid-tone" },
        { id: "a", label: "Node A (v2)", group: "Alpha", tone: "positive" },
        { id: "b", label: "Node B", group: "Beta", shape: "not-a-shape", weight: -3 },
      ],
      [
        null,
        { source: "a" }, // incomplete edge
        { source: "a", target: "ghost" }, // dangling target
        { source: "a", target: "b", label: "calls", style: "dashed" },
        { source: "b", target: "a", label: "acks", style: "bogus" },
        { source: "a", target: "a", label: "retry" },
      ],
      "layered",
    );

    assert.equal(cleaned.nodes.length, 2);
    assert.equal(cleaned.nodes[0].id, "a");
    assert.equal(cleaned.nodes[0].label, "Node A (v2)");
    assert.equal(cleaned.nodes[0].tone, "positive");
    assert.equal(cleaned.nodes[0].shape, "pill");

    assert.equal(cleaned.nodes[1].id, "b");
    assert.equal(cleaned.nodes[1].shape, "pill"); // fallback for layered
    assert.equal(cleaned.nodes[1].weight, 1);

    assert.deepEqual(cleaned.groups, ["Alpha", "Beta"]);

    assert.equal(cleaned.edges.length, 3);
    const ab = cleaned.edges.find((e) => e.source === "a" && e.target === "b");
    const ba = cleaned.edges.find((e) => e.source === "b" && e.target === "a");
    const aa = cleaned.edges.find((e) => e.source === "a" && e.target === "a");
    assert.ok(ab && ba && aa);
    assert.equal(ab.hasReverse, true);
    assert.equal(ab.style, "dashed");
    assert.equal(ba.hasReverse, true);
    assert.equal(ba.style, "solid");
    assert.equal(aa.isSelfLoop, true);
  });

  it("handles non-array inputs cleanly", () => {
    const cleaned = cleanGraph(undefined, null, "force");
    assert.deepEqual(cleaned.nodes, []);
    assert.deepEqual(cleaned.edges, []);
    assert.deepEqual(cleaned.groups, []);
  });
});

describe("computeGraphLayout", () => {
  it("breaks cycles cleanly in layered layout and assigns finite coordinates and layers", () => {
    const result = computeGraphLayout({
      layout: "layered",
      direction: "LR",
      nodes: [
        { id: "a", label: "State A" },
        { id: "b", label: "State B" },
        { id: "c", label: "State C" },
        { id: "d", label: "State D" },
      ],
      edges: [
        { source: "a", target: "b" },
        { source: "b", target: "c" },
        { source: "c", target: "a" }, // 3-cycle back edge
        { source: "b", target: "d" },
        { source: "d", target: "b" }, // 2-cycle back edge
      ],
    });

    assert.equal(result.nodes.length, 4);
    for (const node of result.nodes) {
      assert.ok(Number.isFinite(node.x), `node ${node.id} x should be finite`);
      assert.ok(Number.isFinite(node.y), `node ${node.id} y should be finite`);
      assert.equal(typeof node.layer, "number");
    }
    assert.ok(result.bounds.width > 0);
    assert.ok(result.bounds.height > 0);
  });

  it("respects layered direction orientations LR, RL, TB, BT", () => {
    const chain = {
      nodes: [
        { id: "start", label: "Start" },
        { id: "mid", label: "Middle" },
        { id: "end", label: "End" },
      ],
      edges: [
        { source: "start", target: "mid" },
        { source: "mid", target: "end" },
      ],
    };

    const byDir = (direction: GraphDirection) => {
      const res = computeGraphLayout({ ...chain, layout: "layered", direction });
      return new Map(res.nodes.map((n) => [n.id, n]));
    };

    const lr = byDir("LR");
    assert.ok(lr.get("start")!.x < lr.get("mid")!.x);
    assert.ok(lr.get("mid")!.x < lr.get("end")!.x);

    const rl = byDir("RL");
    assert.ok(rl.get("start")!.x > rl.get("mid")!.x);
    assert.ok(rl.get("mid")!.x > rl.get("end")!.x);

    const tb = byDir("TB");
    assert.ok(tb.get("start")!.y < tb.get("mid")!.y);
    assert.ok(tb.get("mid")!.y < tb.get("end")!.y);

    const bt = byDir("BT");
    assert.ok(bt.get("start")!.y > bt.get("mid")!.y);
    assert.ok(bt.get("mid")!.y > bt.get("end")!.y);
  });

  it("is deterministic and produces non-overlapping finite coordinates for all 4 layouts", () => {
    const modes: GraphLayoutMode[] = ["layered", "force", "radial", "grid"];

    for (const layout of modes) {
      const first = computeGraphLayout({
        nodes: SAMPLE_NODES,
        edges: SAMPLE_EDGES,
        layout,
        highlight: "bus",
      });
      const second = computeGraphLayout({
        nodes: SAMPLE_NODES,
        edges: SAMPLE_EDGES,
        layout,
        highlight: "bus",
      });

      assert.deepEqual(
        first.nodes.map((n) => [n.id, n.x, n.y]),
        second.nodes.map((n) => [n.id, n.x, n.y]),
        `${layout} layout should be deterministic`,
      );

      for (let i = 0; i < first.nodes.length; i++) {
        const a = first.nodes[i];
        assert.ok(Number.isFinite(a.x) && Number.isFinite(a.y));
        for (let j = i + 1; j < first.nodes.length; j++) {
          const b = first.nodes[j];
          const dist = Math.hypot(a.x - b.x, a.y - b.y);
          assert.ok(
            dist > 20,
            `${layout} nodes ${a.id} and ${b.id} overlap (dist=${dist.toFixed(1)})`,
          );
        }
      }

      assert.ok(Number.isFinite(first.bounds.width) && first.bounds.width > 0);
      assert.ok(Number.isFinite(first.bounds.height) && first.bounds.height > 0);
    }
  });

  it("centers the highlighted focal node at the origin in radial layout", () => {
    const res = computeGraphLayout({
      nodes: SAMPLE_NODES,
      edges: SAMPLE_EDGES,
      layout: "radial",
      highlight: "bus",
    });

    const bus = res.nodes.find((n) => n.id === "bus");
    assert.ok(bus);
    assert.equal(bus.x, 0);
    assert.equal(bus.y, 0);
    assert.equal(bus.layer, 0);
  });
});

describe("edge geometry and boundary points", () => {
  it("computes boundary intersections for circle, box, pill, and diamond shapes", () => {
    const base = { x: 100, y: 50, width: 120, height: 48, radius: 24 };
    const circlePt = boundaryPoint({ ...base, shape: "circle" }, 1, 0, 4);
    assert.equal(circlePt.x, 128);
    assert.equal(circlePt.y, 50);

    const boxPt = boundaryPoint({ ...base, shape: "box" }, 1, 0, 4);
    assert.equal(boxPt.x, 164);
    assert.equal(boxPt.y, 50);

    const diamondPt = boundaryPoint({ ...base, shape: "diamond" }, 0, 1, 4);
    assert.equal(diamondPt.x, 100);
    assert.equal(diamondPt.y, 78);
  });

  it("separates opposite-direction edges, parallel edges, and renders self-loops as cubic arcs", () => {
    const a = { x: 0, y: 0, width: 100, height: 40, radius: 24, shape: "box" as const };
    const b = { x: 240, y: 0, width: 100, height: 40, radius: 24, shape: "box" as const };

    const straight = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: false, parallelIndex: 0, parallelCount: 1 },
      a,
      b,
    );
    assert.ok(straight.d.includes(" L "), `expected straight line path, got: ${straight.d}`);

    const ab = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: true, parallelIndex: 0, parallelCount: 1 },
      a,
      b,
    );
    const ba = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: true, parallelIndex: 0, parallelCount: 1 },
      b,
      a,
    );
    assert.ok(ab.d.includes(" Q "), "opposite edge A->B should curve");
    assert.ok(ba.d.includes(" Q "), "opposite edge B->A should curve");
    assert.ok(
      Math.abs(ab.labelY - ba.labelY) > 10,
      `opposite edges should separate vertically (${ab.labelY} vs ${ba.labelY})`,
    );

    const p0 = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: false, parallelIndex: 0, parallelCount: 3 },
      a,
      b,
    );
    const p1 = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: false, parallelIndex: 1, parallelCount: 3 },
      a,
      b,
    );
    const p2 = computeEdgeGeometry(
      { isSelfLoop: false, hasReverse: false, parallelIndex: 2, parallelCount: 3 },
      a,
      b,
    );
    assert.notEqual(p0.d, p1.d);
    assert.notEqual(p1.d, p2.d);
    assert.notEqual(p0.d, p2.d);

    const selfLoop = computeEdgeGeometry(
      { isSelfLoop: true, hasReverse: false, parallelIndex: 0, parallelCount: 1 },
      a,
      a,
    );
    assert.ok(selfLoop.d.includes(" C "), `expected cubic self-loop arc, got: ${selfLoop.d}`);
    assert.ok(selfLoop.labelY < a.y - a.height / 2);
  });
});
