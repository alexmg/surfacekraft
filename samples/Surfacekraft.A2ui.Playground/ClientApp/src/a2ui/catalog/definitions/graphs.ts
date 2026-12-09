import { z } from "zod";
import { def, onAction, tone } from "./shared";

const graphNode = z.object({
  id: z.string().describe("Unique node identifier referenced by edges."),
  label: z.string().describe("Primary label shown on the node."),
  subtitle: z
    .string()
    .optional()
    .describe("Short secondary detail (role, type, or metric)."),
  group: z
    .string()
    .optional()
    .describe("Cluster or category name used for color grouping and legend."),
  tone: tone
    .optional()
    .describe(
      "Semantic color override (default, positive, negative, warning, info, accent).",
    ),
  weight: z
    .number()
    .optional()
    .describe("Relative numeric importance used to scale node size."),
  shape: z
    .enum(["circle", "pill", "box", "diamond"])
    .optional()
    .describe(
      "Node geometry; defaults to pill for layered/grid and circle for force/radial.",
    ),
});

const graphEdge = z.object({
  source: z.string().describe("Origin node id."),
  target: z.string().describe("Destination node id."),
  label: z
    .string()
    .optional()
    .describe("Short relationship label rendered along the edge."),
  weight: z
    .number()
    .optional()
    .describe("Relative numeric strength used to scale stroke width."),
  style: z
    .enum(["solid", "dashed", "dotted"])
    .optional()
    .describe("Edge stroke style."),
  tone: tone.optional().describe("Semantic highlight tone for the edge."),
  bidirectional: z
    .boolean()
    .optional()
    .describe("Draw arrowheads on both ends when directed is true."),
});

export const graphDefinitions = {
  GraphView: def(
    "Charts",
    "Interactive node-and-edge graph visualization (architectures, workflows, knowledge graphs, state machines, networks). nodes [{id,label,subtitle?,group?,tone?,weight?,shape?}], edges [{source,target,label?,weight?,style?,tone?,bidirectional?}].",
    z.object({
      title: z.string().optional(),
      subtitle: z.string().optional(),
      nodes: z.array(graphNode),
      edges: z.array(graphEdge),
      layout: z
        .enum(["force", "layered", "radial", "grid"])
        .optional()
        .describe(
          "Layout algorithm: layered (DAGs/pipelines/architectures), force (general networks), radial (hub-and-spoke), or grid.",
        ),
      direction: z
        .enum(["LR", "TB", "RL", "BT"])
        .optional()
        .describe("Flow direction for layered layout; defaults to LR."),
      directed: z
        .boolean()
        .optional()
        .describe("Show directional arrowheads on edges; defaults to true."),
      interactive: z
        .boolean()
        .optional()
        .describe(
          "Enable pan, zoom, node dragging, and click-to-inspect; defaults to true.",
        ),
      highlight: z
        .string()
        .optional()
        .describe(
          "Node id to pre-select and spotlight with its immediate neighborhood.",
        ),
      selectedNode: z
        .string()
        .optional()
        .describe(
          "Currently selected node id; bind to a @path to read selection in actions.",
        ),
      actionLabel: z
        .string()
        .optional()
        .describe(
          "Label for the optional action button shown in the inspector bar when onAction is bound.",
        ),
      height: z.number().optional(),
    }),
    {
      ...onAction(
        "Fires when the user clicks the graph inspector action button.",
      ),
      writable: ["selectedNode"],
    },
  ),
};
