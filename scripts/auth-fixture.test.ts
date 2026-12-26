import { test, expect } from "bun:test";
import { startAuthFixture } from "./auth-fixture";
import { configureApiClient, checkApiHealth, discordStartUrl, exchangeDeviceCode, refreshSession, fetchMe } from "../src/lib/sync/api-client";

test("loopback callback, single-use exchange and rotating refresh", async () => {
  const fixture = startAuthFixture();
  let received = "";
  const callback = Bun.serve({hostname:"127.0.0.1",port:0,fetch(req) {
    received = new URL(req.url).searchParams.get("code") ?? "";
    return new Response("callback");
  }});
  let access: string|null = null, refresh: string|null = null;
  configureApiClient({
    getApiUrl:()=>fixture.url,getAccessToken:()=>access,getRefreshToken:async()=>refresh,
    onTokensRotated:t=>{access=t.accessToken;refresh=t.refreshToken;},
    onSessionExpired:()=>{access=null;refresh=null;}
  });
  try {
    expect((await checkApiHealth(fixture.url)).version).toBe("fixture");
    const redirectUri = callback.url.origin+"/callback";
    const response = await fetch(discordStartUrl(fixture.url,redirectUri));
    expect(response.ok).toBe(true);
    expect(received.length).toBeGreaterThan(0);
    const args = {code:received,redirectUri,device:{name:"Fixture",platform:process.platform,appVersion:"test"}};
    const first = await exchangeDeviceCode(args);
    access=first.accessToken;refresh=first.refreshToken;
    await expect(exchangeDeviceCode(args)).rejects.toThrow();
    expect((await fetchMe()).user.username).toBe("Fixture");
    const next = await refreshSession();
    expect(next?.refreshToken).not.toBe(first.refreshToken);
    expect(refresh).toBe(next?.refreshToken ?? null);
    refresh=first.refreshToken;
    expect(await refreshSession()).toBeNull();
    expect(access).toBeNull();
  } finally { callback.stop(true); fixture.stop(); }
});
