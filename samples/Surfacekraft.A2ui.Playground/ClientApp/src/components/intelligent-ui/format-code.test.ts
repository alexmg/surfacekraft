import { describe, it } from "node:test";
import assert from "node:assert/strict";
import { highlightCode } from "@/components/start/highlight";
import { formatCss, formatHtml, formatJs } from "./format-code";

describe("formatHtml", () => {
  it("formats single-line minified HTML with indented tags, embedded CSS/JS, and short text elements", () => {
    const input =
      '<!doctype html><html><head><title>Demo</title><style>.card{display:flex;gap:8px;}.card:hover{color:#fff;}</style></head><body><div class="card"><h1>Hi</h1><button data-expr="a > b">Go</button></div><script>function go(){const x=1;if(x){console.log("hi")}}</script></body></html>';

    const out = formatHtml(input);
    const lines = out.split("\n");

    assert.equal(lines[0], "<!doctype html>");
    assert.equal(lines[1], "<html>");
    assert.equal(lines[2], "  <head>");
    assert.equal(lines[3], "    <title>Demo</title>");
    assert.ok(out.includes("      .card {\n        display: flex;\n        gap: 8px;\n      }"));
    assert.ok(out.includes("      .card:hover {\n        color: #fff;\n      }"));
    assert.ok(out.includes('    <div class="card">'));
    assert.ok(out.includes("      <h1>Hi</h1>"));
    assert.ok(out.includes('      <button data-expr="a > b">Go</button>'));
    assert.ok(out.includes("      function go() {\n        const x=1;"));
    assert.ok(lines.at(-1) === "</html>");
  });

  it("handles void tags, self-closing tags, preformatted blocks, and partial streaming HTML", () => {
    const input = '<div class="wrap"><meta charset="utf-8"><br><pre>  a\n  b</pre><svg><circle cx="1" cy="2" r="3"/></svg></div>';
    const out = formatHtml(input);

    assert.equal(
      out,
      [
        '<div class="wrap">',
        '  <meta charset="utf-8">',
        "  <br>",
        "  <pre>  a\n  b</pre>",
        "  <svg>",
        '    <circle cx="1" cy="2" r="3"/>',
        "  </svg>",
        "</div>",
      ].join("\n"),
    );

    const partial = '<div class="card"><span class="uncl';
    assert.equal(formatHtml(partial), '<div class="card">\n  <span class="uncl');
  });

  it("pretty-prints JSON importmaps cleanly", () => {
    const input = '<script type="importmap">{"imports":{"d3":"https://esm.sh/d3"}}</script>';
    assert.equal(
      formatHtml(input),
      [
        '<script type="importmap">',
        "  {",
        '    "imports": {',
        '      "d3": "https://esm.sh/d3"',
        "    }",
        "  }",
        "</script>",
      ].join("\n"),
    );
  });
});

describe("formatCss", () => {
  it("formats minified CSS rules without breaking pseudo-selectors or strings", () => {
    const input =
      ':root{--accent:#2563eb;}a:hover{color:var(--accent);content:"a;b{c}";}div::before{background:url("data:image/svg+xml;utf8,<svg></svg>");}@media (min-width:600px){.a{gap:4px;}}';

    assert.equal(
      formatCss(input),
      [
        ":root {",
        "  --accent: #2563eb;",
        "}",
        "",
        "a:hover {",
        "  color: var(--accent);",
        '  content: "a;b{c}";',
        "}",
        "",
        "div::before {",
        '  background: url("data:image/svg+xml;utf8,<svg></svg>");',
        "}",
        "",
        "@media (min-width:600px) {",
        "  .a {",
        "    gap: 4px;",
        "  }",
        "}",
      ].join("\n"),
    );
  });
});

describe("formatJs", () => {
  it("formats minified JS while keeping for-headers, strings, regexes, and empty blocks intact", () => {
    const input =
      'function run(n){const obj={};const re=/[a-z]{1,3};/g;const s="a;b{c}";for(let i=0;i<n;i++){if(i%2===0){obj[i]=re.test(s)}else{obj[i]=false}}return obj}';

    assert.equal(
      formatJs(input),
      [
        "function run(n) {",
        "  const obj={};",
        "  const re=/[a-z]{1,3};/g;",
        '  const s="a;b{c}";',
        "  for(let i=0;i<n;i++) {",
        "    if(i%2===0) {",
        "      obj[i]=re.test(s)",
        "    } else {",
        "      obj[i]=false",
        "    }",
        "  }",
        "  return obj",
        "}",
      ].join("\n"),
    );
  });

  it("handles line comments, block comments, and division without regex confusion", () => {
    const input = "// header\nconst ratio = a / b / c; /* keep */ const fn=()=>{};";
    assert.equal(
      formatJs(input),
      [
        "// header",
        "const ratio = a / b / c;",
        "/* keep */ const fn=()=>{};",
      ].join("\n"),
    );
  });
});

describe("highlightCode (html, css, js)", () => {
  it("highlights HTML tags, embedded style/script blocks, and escapes text", () => {
    const html =
      '<div data-expr="a > b">1 & 2</div>\n<style>.a { color: #fff; }</style>\n<script>const x = 1;</script>';
    const highlighted = highlightCode(html, "html");

    assert.ok(highlighted.includes("var(--sh-entity)"));
    assert.ok(highlighted.includes("var(--sh-property)"));
    assert.ok(highlighted.includes("var(--sh-string)"));
    assert.ok(highlighted.includes("var(--sh-jsxliterals)"));
    assert.ok(highlighted.includes("1 &amp; 2"));
    assert.ok(highlighted.includes("data-expr"));
    assert.ok(highlighted.includes("a &gt; b"));
    // Embedded script goes through sugar-high.
    assert.ok(highlighted.includes("const"));
  });

  it("highlights CSS custom properties and JS via sugar-high", () => {
    const css = highlightCode(":root { --accent: #2563eb; }", "css");
    assert.ok(css.includes("var(--sh-property)"));
    assert.ok(css.includes("--accent"));
    assert.ok(css.includes("var(--sh-jsxliterals)"));

    const js = highlightCode("const msg = '<img onerror=alert(1)>';", "js");
    assert.ok(js.includes("&lt;img"));
    assert.ok(!js.includes("<img"));
  });
});
