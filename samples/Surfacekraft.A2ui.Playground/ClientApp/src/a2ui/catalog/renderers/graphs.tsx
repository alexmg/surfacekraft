"use client";

import { GraphCanvas } from "./graph/graph-canvas";
import type { RendererMap } from "./types";

export const graphRenderers: RendererMap<"GraphView"> = {
  GraphView: ({ props }) => (
    <GraphCanvas
      title={props.title}
      subtitle={props.subtitle}
      nodes={props.nodes}
      edges={props.edges}
      layout={props.layout}
      direction={props.direction}
      directed={props.directed ?? true}
      interactive={props.interactive ?? true}
      highlight={props.highlight}
      selectedNode={props.selectedNode}
      onSelectNode={(id) => props.setSelectedNode?.(id ?? "")}
      actionLabel={props.actionLabel}
      onAction={props.action}
      height={props.height}
    />
  ),
};
