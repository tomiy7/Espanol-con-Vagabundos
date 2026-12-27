import { FilterXSS } from "xss";

// Editor.js iz Directusa cuva inline HTML (<b>, <i>, <a>, marker...).
// Propustamo samo te tagove; sve ostalo (script, onerror, javascript: linkovi) se uklanja.
const filter = new FilterXSS({
    whiteList: {
        b: [],
        strong: [],
        i: [],
        em: [],
        u: ["class"],
        mark: ["class"],
        code: ["class"],
        br: [],
        a: ["href", "target", "rel"],
    },
    stripIgnoreTag: true,
    stripIgnoreTagBody: ["script", "style"],
});

export function safeHtml(html: string | undefined | null): string {
    return filter.process(html ?? "");
}
