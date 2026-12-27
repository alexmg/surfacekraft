using System.ComponentModel;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Surfacekraft.McpApps;

namespace Surfacekraft.A2ui.Playground.Mcp;

/// <summary>
/// Built-in <c>text/html;profile=mcp-app</c> resource for the Weather MCP App demo,
/// mirroring <c>samples/getting-started/08-McpAppsServer</c>.
/// </summary>
[McpServerResourceType]
public sealed class BuiltInWeatherAppResources
{
    public const string WeatherCardUri = "ui://demo/weather-card.html";

    [McpServerResource(
        UriTemplate = WeatherCardUri,
        Name = "weather-card",
        Title = "Interactive Weather Card",
        MimeType = McpAppConstants.HtmlMimeType)]
    [Description("Interactive MCP App weather widget speaking SEP-1865 JSON-RPC over postMessage.")]
    public static TextResourceContents GetWeatherCard()
    {
        var meta = McpAppResourceBuilder.CreateResourceMeta(
            csp: new McpUiResourceCsp(),
            permissions: [],
            prefersBorder: true);

        return McpAppResourceBuilder.CreateHtmlResource(WeatherCardUri, WeatherCardHtml, meta);
    }

    private const string WeatherCardHtml = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>Weather MCP App</title>
          <style>
            * { box-sizing: border-box; }
            body {
              margin: 0;
              padding: 16px;
              font-family: var(--font-sans, system-ui, -apple-system, sans-serif);
              color: var(--color-text-primary, #111827);
              background: var(--color-background-primary, #ffffff);
            }
            .card {
              display: grid;
              gap: 14px;
              border: 1px solid var(--color-border-tertiary, #e5e7eb);
              border-radius: 12px;
              padding: 16px;
              background: var(--color-background-secondary, #f9fafb);
            }
            .top { display: flex; align-items: baseline; justify-content: space-between; gap: 12px; flex-wrap: wrap; }
            .city { font-size: 18px; font-weight: 700; margin: 0; }
            .temp { font-size: 36px; font-weight: 700; font-variant-numeric: tabular-nums; margin: 0; }
            .meta { display: flex; gap: 16px; flex-wrap: wrap; font-size: 13px; color: var(--color-text-secondary, #6b7280); }
            .actions { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
            button, select {
              font: inherit;
              font-size: 13px;
              padding: 6px 12px;
              border-radius: 8px;
              border: 1px solid var(--color-border-tertiary, #d1d5db);
              background: var(--color-background-primary, #ffffff);
              color: inherit;
              cursor: pointer;
            }
            button.primary { background: #2563eb; border-color: #2563eb; color: #ffffff; font-weight: 600; }
            .status { font-size: 12px; color: var(--color-text-secondary, #6b7280); min-height: 16px; }
          </style>
        </head>
        <body>
          <div class="card">
            <div class="top">
              <div>
                <h1 class="city" id="city">Loading…</h1>
                <div class="meta" id="condition"></div>
              </div>
              <p class="temp" id="temp">--</p>
            </div>
            <div class="meta" id="stats"></div>
            <div class="actions">
              <select id="citySelect" aria-label="Choose city">
                <option value="Melbourne">Melbourne</option>
                <option value="Sydney">Sydney</option>
                <option value="Tokyo">Tokyo</option>
                <option value="London">London</option>
                <option value="Seattle">Seattle</option>
              </select>
              <button type="button" id="toggleUnit">Switch °C / °F</button>
              <button type="button" class="primary" id="alertBtn">Arm 35°C Alert</button>
              <button type="button" id="askBtn">Ask follow-up</button>
            </div>
            <div class="status" id="status"></div>
          </div>
          <script>
            let nextId = 1;
            const pending = new Map();
            let state = { city: "Melbourne", unit: "C" };

            function rpcRequest(method, params) {
              const id = nextId++;
              return new Promise((resolve, reject) => {
                pending.set(id, { resolve, reject });
                window.parent.postMessage({ jsonrpc: "2.0", id, method, params }, "*");
              });
            }

            function rpcNotify(method, params) {
              window.parent.postMessage({ jsonrpc: "2.0", method, params }, "*");
            }

            function reportSize() {
              const h = Math.ceil(document.documentElement.scrollHeight);
              rpcNotify("ui/notifications/size-changed", { height: h });
            }

            function renderPayload(data) {
              if (!data || typeof data !== "object") return;
              if (data.city) {
                state.city = data.city;
                document.getElementById("citySelect").value = data.city;
              }
              if (data.unit) state.unit = data.unit;
              document.getElementById("city").textContent = data.city || state.city;
              document.getElementById("condition").textContent = data.condition || "";
              document.getElementById("temp").textContent =
                data.temperature !== undefined ? `${data.temperature}°${data.unit || state.unit}` : "--";
              document.getElementById("stats").textContent =
                data.humidityPercent !== undefined
                  ? `Humidity ${data.humidityPercent}% · Wind ${data.windKmh} km/h`
                  : "";
              reportSize();
            }

            function parseToolResult(result) {
              if (!result) return null;
              if (result.structuredContent) return result.structuredContent;
              const textBlock = Array.isArray(result.content)
                ? result.content.find((b) => b && b.type === "text" && typeof b.text === "string")
                : null;
              if (textBlock) {
                try { return JSON.parse(textBlock.text); } catch { return null; }
              }
              return typeof result === "object" ? result : null;
            }

            window.addEventListener("message", (event) => {
              const msg = event.data;
              if (!msg || msg.jsonrpc !== "2.0") return;
              if (msg.id !== undefined && pending.has(msg.id)) {
                const { resolve, reject } = pending.get(msg.id);
                pending.delete(msg.id);
                if (msg.error) reject(new Error(msg.error.message || "RPC error"));
                else resolve(msg.result);
                return;
              }
              if (msg.method === "ui/notifications/tool-input" && msg.params) {
                if (msg.params.city) state.city = msg.params.city;
                if (msg.params.unit) state.unit = msg.params.unit;
              } else if (msg.method === "ui/notifications/tool-result") {
                const parsed = parseToolResult(msg.params);
                if (parsed) renderPayload(parsed);
              }
            });

            async function refresh(city, unit) {
              document.getElementById("status").textContent = `Refreshing ${city}…`;
              try {
                const res = await rpcRequest("tools/call", { name: "get_weather", arguments: { city, unit } });
                const parsed = parseToolResult(res);
                if (parsed) renderPayload(parsed);
                document.getElementById("status").textContent = `Updated ${city} via read-only tools/call.`;
              } catch (err) {
                document.getElementById("status").textContent = err.message;
              }
              reportSize();
            }

            document.getElementById("citySelect").addEventListener("change", (e) => {
              refresh(e.target.value, state.unit);
            });
            document.getElementById("toggleUnit").addEventListener("click", () => {
              const nextUnit = state.unit === "C" ? "F" : "C";
              refresh(state.city, nextUnit);
            });
            document.getElementById("alertBtn").addEventListener("click", async () => {
              document.getElementById("status").textContent = "Requesting alert confirmation…";
              try {
                const res = await rpcRequest("tools/call", {
                  name: "set_weather_alert",
                  arguments: { city: state.city, thresholdC: 35 }
                });
                const parsed = parseToolResult(res);
                document.getElementById("status").textContent = parsed?.message || "Alert set.";
              } catch (err) {
                document.getElementById("status").textContent = err.message;
              }
              reportSize();
            });
            document.getElementById("askBtn").addEventListener("click", () => {
              rpcRequest("ui/message", {
                role: "user",
                content: [{ type: "text", text: `Suggest what to pack for ${state.city} given this forecast.` }]
              }).catch(() => {});
            });

            (async () => {
              await rpcRequest("ui/initialize", {
                appInfo: { name: "weather-card", version: "1.0.0" },
                protocolVersion: "2026-01-26"
              }).catch(() => {});
              rpcNotify("ui/notifications/initialized", {});
              reportSize();
            })();
          </script>
        </body>
        </html>
        """;
}
