import { test, expect, mock } from "bun:test";

// Simulate the plugin's in-memory store and separately persisted disk contents.
// In particular, a set() alone must not count as a successful durable save.
const saved = new Map<string, unknown>();
const memory = new Map<string, unknown>();
mock.module("@tauri-apps/plugin-store", () => ({
  load: async (_path: string, options: { defaults: Record<string, unknown> }) => {
    for (const [key, value] of Object.entries(options.defaults)) {
      if (!memory.has(key)) memory.set(key, value);
    }
    return {
      get: async (key: string) => memory.get(key),
      set: async (key: string, value: unknown) => { memory.set(key, value); },
      save: async () => {
        saved.clear();
        for (const [key, value] of memory) saved.set(key, value);
      },
    };
  },
}));

const { DEFAULT_API_URL, getApiUrl, setApiUrl } = await import("../src/lib/settings");

test("an explicitly configured API address survives a store reload", async () => {
  expect(await getApiUrl()).toBe(DEFAULT_API_URL);
  memory.set("gtaPath", "/example/game");
  await setApiUrl(" http://127.0.0.1:3096/ ");
  expect(saved.get("apiUrl")).toBe("http://127.0.0.1:3096");
  expect(saved.get("gtaPath")).toBe("/example/game");

  // Discard unsaved in-memory state, as on application restart.
  memory.clear();
  for (const [key, value] of saved) memory.set(key, value);
  expect(await getApiUrl()).toBe("http://127.0.0.1:3096");

  await setApiUrl("https://example.test/api");
  expect(saved.get("apiUrl")).toBe("https://example.test/api");
});
