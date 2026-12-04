import { createClient } from "npm:@supabase/supabase-js@2.49.4";
const reply=(status:number,body:unknown)=>new Response(JSON.stringify(body),{status,headers:{"content-type":"application/json","cache-control":"no-store"}});
Deno.serve(async req=>{
 if(req.method!=="POST")return reply(405,{error:"method_not_allowed"});
 const url=Deno.env.get("SUPABASE_URL");
 let key=Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")??"";
 if(!key){try{key=JSON.parse(Deno.env.get("SUPABASE_SECRET_KEYS")??"{}").default??"";}catch{}}
 if(!url||!key)return reply(503,{error:"not_configured"});
 // This endpoint exposes only trial clock data, never account information.
 // The device fingerprint is a pseudonymous identifier, not proof of hardware integrity.
 let body;
 try{const raw=await req.text();if(raw.length>1024)return reply(413,{error:"payload_too_large"});body=JSON.parse(raw);}catch{return reply(400,{error:"invalid_json"});}
 if(!body||typeof body.key_fingerprint!=="string"||!/^[a-f0-9]{64}$/.test(body.key_fingerprint))return reply(400,{error:"invalid_device_identity"});
 const db=createClient(url,key,{auth:{persistSession:false}});
 // Do not let an unauthenticated caller create arbitrary clock rows or shorten
 // another device's trial by supplying a forged previous_expiry.
 const {data:claim,error:claimError}=await db.from("zurvan_trial_devices")
  .select("fingerprint").eq("fingerprint",body.key_fingerprint).maybeSingle();
 if(claimError){console.error("device trial claim lookup",claimError.code);return reply(503,{error:"trial_unavailable"});}
 if(!claim){
  return reply(200,{status:"not_started",can_write:false,trial_available:true,
   expires_at:null,days_remaining:0,checked_at:new Date().toISOString()});
 }
 const {data,error}=await db.rpc("zurvan_device_trial_status",{
  p_fingerprint:body.key_fingerprint,p_previous_expiry:null
 });
 if(error){console.error("device trial clock",error.code);return reply(503,{error:"trial_unavailable"});}
 return reply(200,{...data,trial_available:false});
});
