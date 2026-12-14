// Netikras Claude API (Anthropic Messages API) E2E testams ir pilnam scenarijui be tikro rakto.
// Backend'o Anthropic SDK nukreipiamas čia per ANTHROPIC_BASE_URL. Atsakymas sudaromas iš užklausos JSON schemos:
// visi laukai – „nežinoma“ žymės, išskyrus pagrindinius sąskaitos duomenis (žr. SAMPLE).
//   node mock-anthropic.mjs            (prievadas MOCK_ANTHROPIC_PORT, numatytai 4010)
import http from "node:http";

const port = Number(process.env.MOCK_ANTHROPIC_PORT ?? 4010);

/** Reikšmės pagal lauko kelią; kitų laukų reikšmė – nežinoma. */
const SAMPLE = {
  documentKind: "bill",
  matchesCategory: true,
  "provider.name": "Telia",
  planName: "Neribotas 5G",
  contractNumber: "TL-2026-0042",
  documentDate: "2026-12-01",
  "billingPeriod.start": "2026-11-01",
  "billingPeriod.end": "2026-11-30",
  "pricing.monthlyCost": 29.99,
  "pricing.amountDue": 29.99,
  "pricing.currency": "EUR",
  "pricing.vatIncluded": "yes",
  "plan.unlimitedData": "yes",
  "plan.lineCount": 1,
  confidence: "high",
  notes: "Netikro AI atsakymas (E2E).",
};

const requests = [];

function fill(schema, path = "") {
  if (schema.type === "object" && schema.properties) {
    const out = {};
    for (const [key, child] of Object.entries(schema.properties)) out[key] = fill(child, path ? `${path}.${key}` : key);
    return out;
  }
  if (path in SAMPLE) return SAMPLE[path];
  if (Array.isArray(schema.enum)) return schema.enum.includes("unknown") ? "unknown" : schema.enum[0];
  switch (schema.type) {
    case "array":
      return [];
    case "boolean":
      return true;
    case "number":
    case "integer":
      return -1;
    default:
      return "";
  }
}

const server = http.createServer((req, res) => {
  let body = "";
  req.on("data", (chunk) => (body += chunk));
  req.on("end", () => {
    if (req.method === "GET" && req.url === "/health") {
      res
        .writeHead(200, { "content-type": "application/json" })
        .end(JSON.stringify({ ok: true, requests: requests.length }));
      return;
    }
    if (req.method === "GET" && req.url === "/requests") {
      res.writeHead(200, { "content-type": "application/json" }).end(JSON.stringify(requests));
      return;
    }
    if (req.method !== "POST" || !req.url?.startsWith("/v1/messages")) {
      res.writeHead(404).end();
      return;
    }

    const request = JSON.parse(body || "{}");
    const schema = request.output_config?.format?.schema;
    requests.push({
      at: new Date().toISOString(),
      model: request.model,
      beta: req.headers["anthropic-beta"] ?? null,
      hasSchema: !!schema,
    });
    if (!schema) {
      res
        .writeHead(400, { "content-type": "application/json" })
        .end(
          JSON.stringify({
            type: "error",
            error: { type: "invalid_request_error", message: "mock: no output schema" },
          }),
        );
      return;
    }

    const text = JSON.stringify(fill(schema));
    res.writeHead(200, { "content-type": "application/json", "request-id": `req_mock_${requests.length}` }).end(
      JSON.stringify({
        id: `msg_mock_${requests.length}`,
        type: "message",
        role: "assistant",
        model: request.model ?? "claude-mock",
        content: [{ type: "text", text }],
        stop_reason: "end_turn",
        stop_sequence: null,
        usage: { input_tokens: 1200, output_tokens: Math.ceil(text.length / 4) },
      }),
    );
  });
});

server.listen(port, "127.0.0.1", () => console.log(`Netikras Claude API: http://127.0.0.1:${port}`));
