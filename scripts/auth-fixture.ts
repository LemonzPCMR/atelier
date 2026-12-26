// Test-only backend. Never deploy or use real credentials.
import { randomUUID } from "node:crypto";
export function startAuthFixture(port = 0) {
  const codes = new Map<string,string>();
  const refresh = new Set<string>();
  const access = new Set<string>();
  const user = { discordId: "test-user", username: "Fixture", avatar: null, role: "member", status: "approved" };
  function tokens() {
    const accessToken = randomUUID(), refreshToken = randomUUID();
    access.add(accessToken); refresh.add(refreshToken);
    return {accessToken, refreshToken, user};
  }
  const server = Bun.serve({hostname:"127.0.0.1",port,async fetch(req) {
    const url = new URL(req.url);
    console.log("[auth fixture]", req.method, url.pathname);
    if (req.method === "OPTIONS") return new Response(null, {status:204,headers:{"access-control-allow-origin":"*","access-control-allow-methods":"GET, POST, OPTIONS","access-control-allow-headers":"content-type, authorization"}});
    if (req.method === "GET" && url.pathname === "/") return new Response("Atelier local test backend is running. Configure this origin in Atelier; do not log in here directly.");
    const json = (data: unknown, status=200) => Response.json(data,{status,headers:{"access-control-allow-origin":"*"}});
    const error = (status=400) => json({error:"fixture request rejected"},status);
    if(req.method==="GET" && url.pathname==="/health") return json({ok:true,service:"atelier-api",version:"fixture"});
    if(req.method==="GET" && url.pathname==="/api/v1/auth/discord/start") {
      const redirect = url.searchParams.get("redirect_uri") ?? "";
      let target: URL;
      try { target = new URL(redirect); } catch { return error(); }
      if(target.protocol!=="http:" || target.hostname!=="127.0.0.1" || !target.port || target.pathname!=="/callback" || target.username || target.password || target.search || target.hash) return error();
      const code = randomUUID(); codes.set(code,redirect);
      target.searchParams.set("code",code);
      return Response.redirect(target,302);
    }
    if(req.method==="POST" && url.pathname==="/api/v1/auth/device/exchange") {
      const body = await req.json().catch(()=>null) as any;
      if(!body || !codes.has(body.code) || codes.get(body.code)!==body.redirect_uri || !body.device?.platform) return error();
      codes.delete(body.code); return json(tokens());
    }
    if(req.method==="POST" && url.pathname==="/api/v1/auth/device/refresh") {
      const body = await req.json().catch(()=>null) as any;
      if(!body || !refresh.delete(body.refreshToken)) return error(401);
      return json(tokens());
    }
    if(req.method==="GET" && url.pathname==="/api/v1/me") {
      if(!access.has(req.headers.get("authorization")?.replace(/^Bearer /,"") ?? "")) return error(401);
      return json({user,device:{deviceId:"fixture",name:"Fixture"}});
    }
    return error(404);
  }});
  return {url:server.url.origin,stop:()=>server.stop(true)};
}

// Explicit local-only entry point for desktop acceptance testing.
if (import.meta.main) {
  const fixture = startAuthFixture(3095);
  console.log("Temporary authentication fixture: " + fixture.url);
  console.log("Synthetic accounts only. Press Ctrl+C to stop.");
  process.on("SIGINT", () => { fixture.stop(); process.exit(0); });
  process.on("SIGTERM", () => { fixture.stop(); process.exit(0); });
}
