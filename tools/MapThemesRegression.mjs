// Execute the actual style cycle. Only the GL engine and image decoder are replaced.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";
const code = readFileSync(new URL("../src/MFDConnect.UI/Assets/Map/map.js",import.meta.url),"utf8").replace(/\r\n/g, "\n");
const marker = '  try {\n    if (typeof maplibregl === "undefined") {';
assert.equal(code.split(marker).length, 2, "MAP instrumentation marker must occur exactly once");
const layers = new Map(), sources = new Map();
const camera = {pitch:35, zoom:13, center:[5,43], bearing:120};
let hooks, terrain, restores = 0, sample, report;
const chrome={webview:{postMessage:v=>report=v}};
const window = {MfdAircraftPack:{RFAL:"data:image/svg+xml;base64,TEST"}};
vm.runInNewContext(readFileSync(new URL("../src/MFDConnect.UI/Assets/Map/aircraft-library.js",import.meta.url),"utf8"),{window});
const mapStub = {
  hasImage:()=>true, getZoom:()=>camera.zoom, getPitch:()=>camera.pitch,
  getStyle:()=>({sources:{openmaptiles:{type:"vector"}}, layers:[...layers.values()]}),
  setStyle(url,options){
    assert.equal(options.diff,false);
    layers.clear(); sources.clear(); terrain=null;
    sources.set("openmaptiles",{});
    for(const [id,type,category] of [["base","background"],["a","fill","water"],["b","fill","landcover"],
      ["rd","line","transportation"],["capital","symbol","place"],["unknown","raster"]])
      layers.set(id,{id,type,source:"openmaptiles","source-layer":category,paint:{},layout:{"text-field":"name"}});
  },
  getLayer:id=>layers.get(id),getSource:id=>sources.get(id),
  addSource(id,src){assert(!sources.has(id));sources.set(id,{...src,setData(d){this.data=d;}});},
  addLayer(l){assert(!layers.has(l.id));layers.set(l.id,l);},
  setLayoutProperty(id,k,v){(layers.get(id).layout??={})[k]=v;},
  setPaintProperty(id,k,v){(layers.get(id).paint??={})[k]=v;},
  setTerrain(v){terrain=v;}, setPitch(v){camera.pitch=v;}
};
vm.runInNewContext(code.replace(marker,`  map=mapStub; currentPitch=35; registerSilhouetteIcons=function(){restored();};
  expose({onHostMessage,setupLayersAfterStyle,cache,applyTacticalPalette,calculateNmScale}); return;
`+marker),{mapStub,window,chrome,setTimeout:fn=>{sample=fn;return 1;},clearTimeout:()=>{},document:{getElementById:()=>null},console,expose:x=>hooks=x,restored:()=>restores++});
const trail={type:"FeatureCollection",features:[]};
hooks.cache.trail=trail;
hooks.cache.flightPlan=trail;
hooks.cache.trafficVisible=false;
for(const id of ["dark","dark-tactical","dark","aviation","light","satellite","dark-tactical"]){
  hooks.onHostMessage({type:"theme",id});
  hooks.onHostMessage({type:"displaySymbols",opacity:0.6});
  hooks.setupLayersAfterStyle();
  assert.equal(terrain.source,"mfd-terrain");
  assert(layers.has("building-3d"));
  assert.equal(sources.get("trail").data,trail);
  assert.equal(sources.get("flightplan").data,trail);
  assert.equal(layers.get("ownship-symbol").paint["icon-opacity"],0.6);
  assert.deepEqual(camera,{pitch:35,zoom:13,center:[5,43],bearing:120});
  assert.deepEqual(layers.get("unknown").paint,{});
  assert.equal(sources.has("mfd-ign-ortho"),id==="satellite");
  if(id==="satellite"){
    assert.equal(sources.get("mfd-ign-ortho").maxzoom,19);
    assert.match(sources.get("mfd-ign-ortho").tiles[0],/ORTHOIMAGERY\.ORTHOPHOTOS/);
    assert.match(sources.get("mfd-ign-ortho").attribution,/Licence Ouverte/);
    assert(layers.has("mfd-satellite"));
    assert(!layers.has("mfd-hillshade"));
  }
  if(id==="dark-tactical"){
    assert.equal(layers.get("base").paint["background-color"],"#10150f");
    assert.notEqual(layers.get("a").paint["fill-color"],layers.get("b").paint["fill-color"]);
    assert(layers.get("rd").paint["line-color"]);
    assert(layers.get("capital").paint["text-color"]);
  }else for(const layer of ["base","a","b","rd","capital"]) assert.deepEqual(layers.get(layer).paint,{});
}
assert.equal(restores,7);
assert.equal(code.match(/map.on\("style.load"/g).length,1);
console.log("PASS vector palette, style cycles, camera, terrain, buildings, overlay cache, SYM");
function sizes(ownship,traffic){
  assert.equal(layers.get("ownship-symbol").layout["icon-size"],ownship);
  assert.equal(layers.get("traffic-symbol").layout["icon-size"],traffic);
}
sizes(0.72,0.55);
hooks.onHostMessage({type:"aircraftIcons",ownship:150,traffic:50});
sizes(0.72*1.5,0.55*0.5);
hooks.onHostMessage({type:"aircraftIcons",ownship:0,traffic:300});
sizes(0.72*1.5,0.55*0.5);
assert.equal(restores,7);
hooks.onHostMessage({type:"theme",id:"light"});
hooks.setupLayersAfterStyle();
sizes(0.72*1.5,0.55*0.5);
assert.equal(layers.get("ownship-symbol").paint["icon-opacity"],0.6);
console.log("PASS independent icon sizes and style reload");

const title = "AzurPoly Rafale C";
hooks.cache.ownship = {available:true, aircraftTitle:title, lat:43, lon:5, heading:120};
function choose(aircraft, overrideId) {
  hooks.onHostMessage({type:"aircraftIcons",title:aircraft,overrideId,ownship:100,traffic:100});
  const point=sources.get("ownship").data.features[0];
  assert.equal(point.properties.heading,120);
  return point.properties.aircraftIcon;
}
assert.match(choose(title,"generic-uav"),/generic-uav/);
assert.match(choose("Different title","generic-uav"),/pack-RFAL/);
assert.match(choose(title,"pack-ABSENT"),/pack-RFAL/);
assert.match(choose(title,null),/pack-RFAL/);
console.log("PASS ownship override, title isolation and reset through MAP host messages");
const route=[{id:"s",geometryType:"LineString",coordinates:[[1,2],[3,4]]}];
const stops=[{id:"w",geometryType:"Point",coordinates:[[1,2]],properties:{name:"TEST"}}];
hooks.onHostMessage({type:"updateFlightPlan",features:route,visible:true});
hooks.onHostMessage({type:"updateWaypoints",features:stops,visible:false});
assert.equal(sources.get("flightplan").data.features[0].geometry.coordinates.length,2);
assert.equal(layers.get("waypoints-label").layout.visibility,"none");
hooks.onHostMessage({type:"overlayVisibility",overlays:[{id:"overlay.waypoint",visible:true},{id:"overlay.flightplan",visible:false}]});
hooks.onHostMessage({type:"theme",id:"dark-tactical"});
hooks.setupLayersAfterStyle();
assert.equal(layers.get("flightplan-line").layout.visibility,"none");
assert.equal(layers.get("waypoints-circle").layout.visibility,"visible");
assert.equal(sources.get("waypoints").data.features[0].properties.name,"TEST");
assert.equal(layers.get("flightplan-line").paint["line-opacity"],0.95*0.6);
for(const type of ["updateWaypoints","updateFlightPlan"]) hooks.onHostMessage({type,clear:true});
for(const id of ["flightplan","waypoints"]) assert.equal(sources.get(id).data.features.length,0);
console.log("PASS FPL/WPT toggles, labels, SYM, style restoration and clearing");

for (const [nmPerPixel,expected] of [[0.1,10],[0.001,0.1],[0.5,50],[2,200]]) {
  const scale=hooks.calculateNmScale(w=>w*nmPerPixel,120);
  assert(Math.abs(scale.nm-expected)<1e-8);
  assert(Math.abs(scale.width*nmPerPixel-expected)<0.04);
}
assert.equal(hooks.calculateNmScale(()=>NaN,120),null);
const nonlinear=hooks.calculateNmScale(w=>w*w/1000,120);
assert.equal(nonlinear.nm,10);
assert(Math.abs(nonlinear.width-100)<0.02);
console.log("PASS dynamic NM scale and satellite theme");

const tfcRows = [
  {id:"a",coordinates:[[5,43]],properties:{aircraftModel:"Rafale école",heading:"123.5"}},
  {id:"b",coordinates:[[5,43]],properties:{aircraftType:"JetFighter"}},
  {id:"c",coordinates:[[5,43]],properties:{tag:"UNKNOWN",heading:""}}
];
hooks.onHostMessage({type:"updateTraffic",features:tfcRows,visible:true});
for (const zoom of [9,15]) {
  camera.zoom=zoom;
  hooks.onHostMessage({type:"theme",id:zoom===9?"aviation":"dark"});
  hooks.setupLayersAfterStyle();
  const f=sources.get("traffic").data.features;
  assert.equal(f.length,3);
  assert.match(f[0].properties.aircraftIcon,/pack-RFAL-ff7a45/);
  assert.equal(f[0].properties.heading,123.5);
  assert.match(f[1].properties.aircraftIcon,/generic-fighter/);
  assert.match(f[2].properties.aircraftIcon,/generic-airplane/);
  assert(!("heading" in f[2].properties));
  assert.equal(layers.get("traffic-symbol").layout["icon-allow-overlap"],true);
  assert.equal(layers.get("traffic-symbol").paint["icon-opacity"],0.6);
}
console.log("PASS TFC model, Pinhead, numeric rotation, overlapping contacts, zoom and style");
window.chrome=chrome;
mapStub.project=()=>({x:1,y:2});
mapStub.getCanvas=()=>({clientWidth:100,clientHeight:100});
mapStub.queryRenderedFeatures=({layers})=>sources.get("traffic").data.features.slice(0,layers[0]==="traffic-symbol"?2:1);
hooks.onHostMessage({type:"updateTraffic",trace:true,revision:72,features:tfcRows,visible:true});
sample();
assert.equal(report,"tfc:72,3,3,2,1,1,2,0,1");
console.log("PASS anonymous diagnostics separate GeoJSON, viewport, symbols and labels");

// Synthetic NAVAID preview only. No live source is enabled by this fixture.
const aids=[
  {id:"VOR:AA:ABC",geometryType:"Point",coordinates:[[1,2]],properties:{name:"ABC VOR\n113.50 MHz"}},
  {id:"NDB:BB:ABC",geometryType:"Point",coordinates:[[3,4]],properties:{name:"ABC NDB"}}
];
hooks.onHostMessage({type:"updateNavigation",features:aids,visible:true});
hooks.onHostMessage({type:"updateFlightPlan",features:route,visible:true});
hooks.onHostMessage({type:"updateWaypoints",features:stops,visible:true});
for (const zoom of [9,15]) {
  camera.zoom=zoom;
  hooks.onHostMessage({type:"theme",id:zoom===9?"aviation":"dark-tactical"});
  hooks.setupLayersAfterStyle();
  assert.deepEqual(Array.from(sources.get("navigation").data.features,f=>f.properties.name),
                   aids.map(f=>f.properties.name));
  const layout=layers.get("navigation-label").layout;
  assert.equal(layout["text-field"][1][1],"name");
  assert.notEqual(layout["text-allow-overlap"],true);
  for(const id of ["flightplan","waypoints","traffic"])
    assert.ok(sources.get(id).data.features.length>0);
}
hooks.onHostMessage({type:"overlayVisibility",overlays:[{id:"overlay.navigation",visible:false}]});
assert.equal(layers.get("navigation-label").layout.visibility,"none");
hooks.onHostMessage({type:"updateNavigation",clear:true});
assert.equal(sources.get("navigation").data.features.length,0);
console.log("PASS NAVAID preview, collision policy, theme, zoom, TFC/FPL/WPT coexistence");
