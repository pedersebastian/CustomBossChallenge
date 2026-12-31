// Reads a mod's ModHelperData (.cs, .json or .txt), the file Mod Helper's mod browser reads about a mod (#509). Anyone
// can write one, so what comes out is plain text on one line, without control characters, and not longer than a card holds.

export interface ModInfo {
  /** "" when the file has none */
  name: string;
  description: string;
  author: string;
  version: string;
  /** The game version the mod was made for, or "" */
  worksOn: string;
  /** The icon's path in the repository: Icon.png unless the file has another .png */
  icon: string;
  /** The repository the file says it belongs to, or "" */
  repoOwner: string;
  repoName: string;
}

/** The icon Mod Helper uses when the file names none */
export const DEFAULT_ICON = "Icon.png";

/** More than any real file holds; the rest isn't read */
const MAX_FILE = 64 * 1024;

type Token = { kind: "word" | "text" | "sign"; value: string };

const ESCAPES: Record<string, string> = { n: "\n", r: "\r", t: "\t", "0": "\0", a: "\x07", b: "\b", f: "\f", v: "\v", e: "\x1b" };

/** One regular "..." from the quote at `start`; it ends at the line's end when its quote is missing */
function readRegular(source: string, start: number): { value: string; end: number } {
  let value = "";
  let i = start + 1;
  while (i < source.length) {
    const c = source[i];
    if (c === '"') return { value, end: i + 1 };
    if (c === "\n" || c === "\r") break;
    if (c !== "\\") {
      value += c;
      i++;
      continue;
    }
    const code = /^(?:u([0-9a-fA-F]{4})|U([0-9a-fA-F]{8})|x([0-9a-fA-F]{1,4}))/.exec(source.slice(i + 1, i + 10));
    if (code) {
      const point = parseInt(code[1] ?? code[2] ?? code[3], 16);
      value += point <= 0x10ffff ? String.fromCodePoint(point) : "";
      i += 1 + code[0].length;
    } else {
      const next = source[i + 1] ?? "";
      value += ESCAPES[next] ?? next;
      i += 2;
    }
  }
  return { value, end: i };
}

/** C#'s words, texts and signs, without its comments: a value that is commented out isn't the mod's */
function tokens(source: string): Token[] {
  const found: Token[] = [];
  let i = 0;
  while (i < source.length) {
    const rest = source.slice(i, i + 2);
    if (rest === "//") {
      const end = source.indexOf("\n", i);
      i = end < 0 ? source.length : end;
    } else if (rest === "/*") {
      const end = source.indexOf("*/", i + 2);
      i = end < 0 ? source.length : end + 2;
    } else if (rest === '@"') {
      // Verbatim: only "" is special
      let value = "";
      i += 2;
      while (i < source.length) {
        if (source[i] !== '"') value += source[i++];
        else if (source[i + 1] === '"') {
          value += '"';
          i += 2;
        } else break;
      }
      i++;
      found.push({ kind: "text", value });
    } else if (source.startsWith('"""', i)) {
      // Raw: ends at as many quotes as it starts with
      let quotes = 3;
      while (source[i + quotes] === '"') quotes++;
      const end = source.indexOf('"'.repeat(quotes), i + quotes);
      found.push({ kind: "text", value: source.slice(i + quotes, end < 0 ? source.length : end) });
      i = end < 0 ? source.length : end + quotes;
    } else if (source[i] === '"') {
      const { value, end } = readRegular(source, i);
      found.push({ kind: "text", value });
      i = end;
    } else if (/[A-Za-z_]/.test(source[i])) {
      let end = i + 1;
      while (end < source.length && /\w/.test(source[end])) end++;
      found.push({ kind: "word", value: source.slice(i, end) });
      i = end;
    } else {
      if (/\S/.test(source[i])) found.push({ kind: "sign", value: source[i] });
      i++;
    }
  }
  return found;
}

/** Every Name = "text" in the file, with texts joined by +; the first one counts, as in Mod Helper */
function readAssignments(source: string): Map<string, string> {
  const values = new Map<string, string>();
  const list = tokens(source);
  for (let i = 0; i + 2 < list.length; i++) {
    const [word, equals, first] = [list[i], list[i + 1], list[i + 2]];
    if (word.kind !== "word" || equals.kind !== "sign" || equals.value !== "=" || first.kind !== "text") continue;
    let value = first.value;
    let at = i + 3;
    while (list[at]?.kind === "sign" && list[at].value === "+" && list[at + 1]?.kind === "text") {
      value += list[at + 1].value;
      at += 2;
    }
    if (!values.has(word.value)) values.set(word.value, value);
  }
  return values;
}

function readJson(source: string): Map<string, string> | null {
  try {
    const json: unknown = JSON.parse(source);
    if (typeof json !== "object" || json === null || Array.isArray(json)) return null;
    return new Map(Object.entries(json).filter((entry): entry is [string, string] => typeof entry[1] === "string"));
  } catch {
    return null;
  }
}

/**
 * Text from outside as one line to show: control characters and line breaks become spaces, characters that turn the
 * writing direction around or can't be seen are taken out, and it is cut at `max` characters.
 */
export function cleanText(text: string, max: number): string {
  const line = text
    .replace(/[\u061c\u200b\u200e\u200f\u202a-\u202e\u2060-\u2069\ufeff]/g, "")
    .replace(/[\s\u0000-\u001f\u007f-\u009f]+/g, " ")
    .trim();
  const letters = [...line];
  return letters.length <= max ? line : `${letters.slice(0, max - 1).join("").trimEnd()}…`;
}

/** Whether the text can be part of an address: half of a surrogate pair can't, and encodeURIComponent throws on it */
function canEncode(text: string): boolean {
  try {
    encodeURIComponent(text);
    return true;
  } catch {
    return false;
  }
}

/** The icon's path when it is a .png inside the repository, else the default */
function iconPath(path: string): string {
  const parts = path.split("/");
  const inside = parts.every((part) => part !== "" && part !== "." && part !== "..");
  return inside && /\.png$/i.test(path) && !/[\\\u0000-\u001f]/.test(path) && path.length <= 200 && canEncode(path) ? path : DEFAULT_ICON;
}

/** What the file says about the mod, or null when it isn't a ModHelperData with a version, which Mod Helper refuses too */
export function readModHelperData(file: string): ModInfo | null {
  const source = file.slice(0, MAX_FILE).replace(/^\ufeff/, "").trimStart();
  const values = source.startsWith("{") ? readJson(source) : readAssignments(source);
  if (!values) return null;
  const read = (key: string, max: number): string => cleanText(values.get(key) ?? "", max);

  const version = read("Version", 30);
  if (!/\d/.test(version)) return null;
  const worksOn = read("WorksOnVersion", 20);
  return {
    name: read("Name", 60),
    description: read("Description", 400),
    author: read("Author", 40),
    version,
    worksOn: /\d/.test(worksOn) ? worksOn : "",
    icon: iconPath(values.get("Icon") ?? DEFAULT_ICON),
    repoOwner: read("RepoOwner", 100),
    repoName: read("RepoName", 100),
  };
}
