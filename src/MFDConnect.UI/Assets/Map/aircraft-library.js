/* MIT resolver. Pinhead fallback SVGs: CC0-1.0, see licenses/. Optional GPL pack is separate data. */
(function (global) {
  "use strict";
  var generic = {"fighter":"data:image/svg+xml;charset=utf-8,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%2015%2015%22%3E%0A%20%20%3Cpath%20d%3D%22M7.5%200L6.5%203.5L5.5%204.5L5.5%206.5L2%2010.31L2.92%2011.25L5.5%2012L3.83%2014.06L5.67%2015L6.5%2014L6.5%2013L8.5%2013L8.5%2014L9.33%2015L11.17%2014.06L9.5%2012L12.08%2011.25L13%2010.31L9.5%206.5L9.5%204.5L8.5%203.5z%22%2F%3E%0A%3C%2Fsvg%3E","airplane":"data:image/svg+xml;charset=utf-8,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%2015%2015%22%3E%0A%20%20%3Cpath%20d%3D%22M7.5%200C8%200%209%201.5%209%203L9%204.5L15%2010.5L15%2011.5L9%208.75L9%2012L10.99%2014L10.99%2015L7.49%2013.75L3.99%2015L3.99%2014L6%2012L6%208.75L0%2011.5L0%2010.5L6%204.5L6%203C6%201.5%207%200%207.5%200Z%22%2F%3E%0A%3C%2Fsvg%3E","propeller":"data:image/svg+xml;charset=utf-8,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%2015%2015%22%3E%0A%20%20%3Cpath%20d%3D%22M6.82%200.68H4.77C4.09%200.68%204.09%200%204.77%200h5.45c0.68%200%200.68%200.68%200%200.68H8.18c0%200%200.82%200.59%200.82%201.95V4h6v2L9%208l-0.5%205l2.5%201.32V15H4v-0.68L6.5%2013L6%208L0%206V4h6V2.64C6%201.27%206.82%200.68%206.82%200.68z%22%2F%3E%0A%3C%2Fsvg%3E","uav":"data:image/svg+xml;charset=utf-8,%3Csvg%20xmlns%3D%22http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%22%20viewBox%3D%220%200%2015%2015%22%3E%0A%20%20%3Cpath%20d%3D%22M12.38%200C13.82%200%2015%201.18%2015%202.63C15%204.07%2013.82%205.25%2012.38%205.25C11.95%205.25%2011.55%205.15%2011.19%204.97L9.93%207.5L11.19%2010.03C11.55%209.85%2011.95%209.75%2012.38%209.75C13.82%209.75%2015%2010.93%2015%2012.38C15%2013.82%2013.82%2015%2012.38%2015C10.93%2015%209.75%2013.82%209.75%2012.38C9.75%2011.95%209.85%2011.55%2010.03%2011.19L7.5%209.93L4.97%2011.19C5.15%2011.55%205.25%2011.95%205.25%2012.38C5.25%2013.82%204.07%2015%202.63%2015C1.18%2015%200%2013.82%200%2012.38C0%2010.93%201.18%209.75%202.63%209.75C3.05%209.75%203.45%209.85%203.81%2010.03L5.07%207.5L3.81%204.97C3.45%205.15%203.05%205.25%202.63%205.25C1.18%205.25%200%204.07%200%202.63C0%201.18%201.18%200%202.63%200C4.07%200%205.25%201.18%205.25%202.63C5.25%203.05%205.15%203.45%204.97%203.81L7.5%205.07L10.03%203.81C9.85%203.45%209.75%203.05%209.75%202.63C9.75%201.18%2010.93%200%2012.38%200ZM12.38%2011.25C12.19%2011.25%2012.02%2011.29%2011.86%2011.37L12.2%2012.04C12.25%2012.02%2012.31%2012%2012.38%2012C12.58%2012%2012.75%2012.17%2012.75%2012.38C12.75%2012.58%2012.58%2012.75%2012.38%2012.75C12.17%2012.75%2012%2012.58%2012%2012.38C12%2012.31%2012.02%2012.25%2012.04%2012.2L11.37%2011.86C11.29%2012.02%2011.25%2012.19%2011.25%2012.38C11.25%2013%2011.75%2013.5%2012.38%2013.5C13%2013.5%2013.5%2013%2013.5%2012.38C13.5%2011.75%2013%2011.25%2012.38%2011.25ZM2.63%2011.25C2%2011.25%201.5%2011.75%201.5%2012.38C1.5%2013%202%2013.5%202.63%2013.5C3.25%2013.5%203.75%2013%203.75%2012.38C3.75%2012.19%203.71%2012.02%203.63%2011.86L2.96%2012.2C2.98%2012.25%203%2012.31%203%2012.38C3%2012.58%202.83%2012.75%202.63%2012.75C2.42%2012.75%202.25%2012.58%202.25%2012.38C2.25%2012.17%202.42%2012%202.63%2012C2.69%2012%202.75%2012.02%202.8%2012.04L3.14%2011.37C2.98%2011.29%202.81%2011.25%202.63%2011.25ZM2.63%201.5C2%201.5%201.5%202%201.5%202.63C1.5%203.25%202%203.75%202.63%203.75C2.81%203.75%202.98%203.71%203.14%203.63L2.8%202.96C2.75%202.98%202.69%203%202.63%203C2.42%203%202.25%202.83%202.25%202.63C2.25%202.42%202.42%202.25%202.63%202.25C2.83%202.25%203%202.42%203%202.63C3%202.69%202.98%202.75%202.96%202.8L3.63%203.14C3.71%202.98%203.75%202.81%203.75%202.63C3.75%202%203.25%201.5%202.63%201.5ZM12.38%201.5C11.75%201.5%2011.25%202%2011.25%202.63C11.25%202.81%2011.29%202.98%2011.37%203.14L12.04%202.8C12.02%202.75%2012%202.69%2012%202.63C12%202.42%2012.17%202.25%2012.38%202.25C12.58%202.25%2012.75%202.42%2012.75%202.63C12.75%202.83%2012.58%203%2012.38%203C12.31%203%2012.25%202.98%2012.2%202.96L11.86%203.63C12.02%203.71%2012.19%203.75%2012.38%203.75C13%203.75%2013.5%203.25%2013.5%202.63C13.5%202%2013%201.5%2012.38%201.5Z%22%2F%3E%0A%3C%2Fsvg%3E"};
  var pack = global.MfdAircraftPack || {};
  var aliases = {
    RFAL:["RAFALE"], F16:["F 16","FIGHTING FALCON","VIPER"], F15:["F 15","STRIKE EAGLE"],
    F18H:["F A 18E","F A 18F","F 18E","F 18F","SUPER HORNET"], F18S:["F A 18C","F A 18D","F 18C","F 18D","HORNET"],
    F22:["F 22","RAPTOR"], F35:["F 35","LIGHTNING II"], A10:["A 10","THUNDERBOLT II"],
    EUFI:["EUROFIGHTER","TYPHOON"], MIRA:["MIRAGE 2000"], MRF1:["MIRAGE F1"], SB39:["GRIPEN","JAS 39"],
    A400:["A400M","A400 M","ATLAS"], C130:["C 130","HERCULES"], C17:["C 17","GLOBEMASTER III"],
    C5M:["C 5M","C 5","GALAXY"], C160:["C 160","TRANSALL"], C295:["C 295"], CN35:["CN 235"],
    H60:["UH 60","HH 60","MH 60","BLACK HAWK","BLACKHAWK","SEAHAWK"],
    H47:["CH 47","MH 47","CHINOOK"], H64:["AH 64","APACHE"], NH90:["NH 90"], TIGR:["TIGER","TIGRE","EC 665"],
    GAZL:["GAZELLE","SA 342"], UH1:["UH 1","HUEY"], MI24:["MI 24","HIND"], LYNX:["LYNX"],
    EC35:["H135","H 135","EC 135"], EC45:["H145","H 145","EC 145"], R44:["ROBINSON R44","R 44"],
    "V22 slow":["V22","V 22","OSPREY"], "TOR slow":["TORNADO","PANAVIA TORNADO"],
    "B1 slow":["B1","B 1","LANCER"], B52:["B 52","STRATOFORTRESS"],
    A20N:["A320NEO","A320 NEO"], A21N:["A321NEO","A321 NEO"], A320:["A 320"], A321:["A 321"],
    A388:["A380","A 380"], A359:["A350 900"], A35K:["A350 1000"], B738:["737 800","B737 800"],
    B38M:["737 MAX 8","B737 MAX 8"], B77W:["777 300ER","B777 300ER"], B789:["787 9","B787 9"],
    C172:["CESSNA 172","C 172","SKYHAWK"], C208:["CESSNA 208","CARAVAN"], SR22:["SR 22","CIRRUS SR22"],
    P28A:["PA 28","CHEROKEE"], PC12:["PC 12"], B350:["KING AIR 350","BE350"], DA42:["DA 42","DIAMOND DA42"]
  };
  var representatives = {fighter:"F16", militarytransport:"C130", militaryhelicopter:"H60", helicopter:"EC35",
    airliner:"A320", businessjet:"C750", generalaviation:"C172", turboprop:"AT75", glider:"AS21",
    tiltrotor:"V22 slow", uav:"Q4"};
  var fallback = {fighter:"fighter", militarytransport:"propeller", airliner:"airplane", businessjet:"airplane",
    generalaviation:"propeller", turboprop:"propeller", glider:"airplane", tiltrotor:"propeller", uav:"uav", unknown:"airplane"};
  function norm(value) { return String(value || "").toUpperCase().replace(/[^A-Z0-9]+/g," ").trim(); }
  function contains(text, token) { return (" "+text+" ").indexOf(" "+norm(token)+" ") >= 0; }
  function category(text, kind) {
    var compact = text.replace(/ /g,"");
    if (/MILITARYHELICOPTER|ATTACKHELICOPTER/.test(compact)) return "militaryhelicopter";
    if (/JETFIGHTER|FIGHTERJET|FIGHTER|COMBATAIRCRAFT/.test(compact)) return "fighter";
    if (/MILITARYTRANSPORT|MILITARYCARGO/.test(compact)) return "militarytransport";
    if (/TILTROTOR|CONVERTIPLANE|OSPREY/.test(compact)) return "tiltrotor";
    if (/HELICOPTER|ROTORCRAFT/.test(compact) || kind === "helicopter") return "helicopter";
    if (/AIRLINER|COMMERCIALJET|PASSENGERJET/.test(compact)) return "airliner";
    if (/BUSINESSJET|PRIVATEJET/.test(compact)) return "businessjet";
    if (/TURBOPROP/.test(compact)) return "turboprop";
    if (/GENERALAVIATION|LIGHTAIRCRAFT|PISTON|PROPELLER/.test(compact)) return "generalaviation";
    if (/GLIDER|SAILPLANE/.test(compact)) return "glider";
    if (/UAV|DRONE|UNMANNED/.test(compact)) return "uav";
    return "unknown";
  }
  var knownCategories = {};
  Object.keys(representatives).forEach(function(k){knownCategories[representatives[k]]=k;});
  [["fighter","RFAL F15 F18H F18S F22 F35 A10 EUFI MIRA MRF1 SB39 A4 F5 HAWK L159 AJET M326 T38"],
   ["militarytransport","A400 C17 C5M C160 C295 CN35 AN12 AN26 IL76 A124 A225"],
   ["militaryhelicopter","H47 H64 NH90 TIGR GAZL UH1 MI24 LYNX"],
   ["helicopter","EC20 EC45 R44 AS32 AS65 S61"],
   ["generalaviation","C172 C208 SR22 P28A DA42 PA46 DO27"],
   ["turboprop","PC12 B350 AT45 AT75 DH8C DH8D"],
   ["airliner","A19N A20N A21N A318 A319 A321 A332 A333 A359 A35K A388 B738 B38M B739 B744 B748 B77W B789 E170 E195 CRJ9"],
   ["businessjet","C25B FA7X GLF6 LJ35 E35L"]].forEach(function(row){row[1].split(" ").forEach(function(code){knownCategories[code]=row[0];});});
  var codes = Array.from(new Set(Object.keys(pack).concat(Object.keys(aliases),Object.keys(knownCategories))))
    .filter(function(code){return code !== "Unidentified" && code !== "CVN-65";})
    .sort(function(a,b){return b.length-a.length;});
  var cache = new Map();
  function resolve(identity) {
    identity = identity || {};
    var fields = [identity.model,identity.type,identity.title].map(norm);
    var key = fields.join("|")+"|"+(identity.kind||"");
    if(cache.has(key)) return cache.get(key);
    var code = null;
    // Exact type/model first, then explicit aliases in title/livery. Avoid single-letter or substring matches.
    for(var i=0;i<fields.length && !code;i++){
      code=codes.find(function(c){return norm(c)===fields[i];}) || null;
    }
    if(!code) {
      // Prefer longer aliases (Super Hornet before Hornet).
      var candidates=[];
      codes.forEach(function(c){
        [c].concat(aliases[c]||[]).forEach(function(a){if(norm(a).length>=3)candidates.push({code:c,alias:norm(a)});});
      });
      candidates.sort(function(a,b){return b.alias.length-a.alias.length;});
      for(var j=0;j<fields.length&&!code;j++){
        var match=candidates.find(function(c){return contains(fields[j],c.alias);});
        if(match)code=match.code;
      }
    }
    var cat=knownCategories[code] || category(fields.join(" "),identity.kind);
    var selected=code && pack[code] ? code : representatives[cat];
    var result=selected && pack[selected] ? {id:"pack-"+selected,src:pack[selected],category:cat,code:code} :
      {id:"generic-"+(fallback[cat]||"airplane"),src:generic[fallback[cat]||"airplane"],category:cat,code:code};
    // Keep the existing correctly oriented helicopter symbol if no top-view pack image is present.
    if(!pack[selected] && (cat==="helicopter"||cat==="militaryhelicopter")) result={id:"helicopter",src:null,category:cat,code:code};
    if(cache.size>=2048)cache.clear();
    cache.set(key,result);
    return result;
  }
  // Only ids from the local inventory can override a match. Never accept a URL.
  var inventory = new Map();
  inventory.set("helicopter", {id:"helicopter",src:null});
  function addIcons(prefix, source) {
    Object.keys(source).forEach(function (key) {
      if (!/^[a-zA-Z0-9_ .()+-]{1,96}$/.test(key) ||
          typeof source[key] !== "string" || !source[key].startsWith("data:image/svg+xml")) return;
      var id = prefix + key;
      inventory.set(id, {id:id,src:source[key]});
    });
  }
  addIcons("generic-",generic);
  addIcons("pack-",pack);
  global.MfdAircraftIcons={
    resolve:resolve,
    available:function(){return Array.from(inventory.keys()).sort();},
    select:function(identity,id){return inventory.get(id) || resolve(identity);}
  };
})(typeof window !== "undefined" ? window : globalThis);
