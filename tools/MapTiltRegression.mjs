// Run from the repository root: node tools/MapTiltRegression.mjs
// Exercise the real map.js handlers, replacing only WebView/MapLibre and layer setup.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const source = readFileSync(new URL("../src/MFDConnect.UI/Assets/Map/map.js", import.meta.url), "utf8").replace(/\r\n/g, "\n");
const marker = '  try {\n    if (typeof maplibregl === "undefined") {';
assert.equal(source.split(marker).length, 2, "MAP instrumentation marker must occur exactly once");
const instrumented = source.replace(marker, `  map = mapStub;
  ensureBusinessLayers = function () {};
  setLayerVisibility = function () {};
  expose({applyNavigation, applyTraffic, reinjectCachedData, applyOwnship, applyTilt, scheduleAltitudeProjection, refreshAltitudeProjection});
  return;
` + marker);

const frames = [];
const layers = new Map();
let hooks, jumps = 0, pitch = 0, writes = 0, depth = 0, maxDepth = 0, lastCamera;
const mapStub = {
  getPitch: () => pitch, getZoom: () => 10, getCenter: () => [2,44],
  getBearing: () => 0, project: () => ({x:100,y:100}),
  unproject: () => ({lng:2,lat:44.01}),
  getSource: id => ({setData: data => { writes++; layers.set(id,data); }}),
  jumpTo(options) {
    jumps++;
    lastCamera = options;
    pitch = options.pitch ?? pitch;
    depth++;
    maxDepth = Math.max(depth, maxDepth);
    assert.ok(depth <= 1, "recursive camera move");
    hooks.scheduleAltitudeProjection();
    hooks.scheduleAltitudeProjection();
    depth--;
  },
  setPitch(value) { this.jumpTo({pitch:value}); },
  easeTo(options) { this.jumpTo(options); },
};
vm.runInNewContext(instrumented, {
  mapStub, expose: value => { hooks = value; },
  document: {getElementById: () => null},
  window: {requestAnimationFrame: callback => frames.push(callback)},
});
const ownship = {
  available:true, lon:2, lat:44, centerLon:2, centerLat:44,
  altitude:15000, pitch:25, follow:true, zoom:10,
};
function flush(expectedJumps, expectedPitch) {
  assert.equal(frames.length,1, "coalesced camera events");
  frames.shift()();
  assert.equal(jumps,expectedJumps, "projection must not move camera");
  assert.equal(pitch,expectedPitch);
  assert.equal(layers.get("navigation").features[0].properties.name,"ABC NDB");
  assert.equal(frames.length,0, "no recurring refresh");
}
hooks.applyNavigation({visible:true,features:[{id:"NDB:AA:ABC",geometryType:"Point",coordinates:[[1,2]],properties:{name:"ABC NDB"}}]});
hooks.applyOwnship(ownship);
flush(1,25);
hooks.applyTilt({pitch:30});
flush(2,30);
hooks.applyOwnship({...ownship,pitch:0});
flush(3,0);
hooks.applyOwnship({...ownship,pitch:25,follow:false,centerLon:3,centerLat:45,bearing:0,zoom:12});
flush(4,25);
assert.equal(lastCamera.center[0],3);
assert.equal(lastCamera.center[1],45);
assert.equal(lastCamera.zoom,12);
assert.equal(lastCamera.bearing,0);
assert.equal(maxDepth,1);
assert.ok(writes>0);
console.log("PASS: follow, free, tilt, flat, projection coalescing; no recursive camera moves.");
hooks.applyTraffic({visible:true, features:[{id:"synthetic", geometryType:"Point",
  coordinates:[[2,44]], properties:{altitude:123,tag:"UNKNOWN"}}]});
const targets = () => layers.get("traffic").features;
assert.equal(targets().length,1);
assert.match(targets()[0].properties.label,/123 FT/);
assert.equal(targets()[0].properties.callsign,undefined);
hooks.refreshAltitudeProjection();
assert.equal(targets().length,1);
layers.clear();
hooks.reinjectCachedData();
assert.equal(layers.get("navigation").features[0].properties.name,"ABC NDB");
assert.equal(targets().length,1);
hooks.applyTraffic({clear:true,visible:false});
hooks.reinjectCachedData();
assert.equal(layers.get("navigation").features[0].properties.name,"ABC NDB");
for (const id of ["traffic","traffic-ground","traffic-stems"])
  assert.equal(layers.get(id).features.length,0);
console.log("PASS: traffic survives projection and style replay, clear removes all layers.");
