/* MFDConnect MAP host — MapLibre + GeoLibre/OpenFreeMap + terrain/buildings 3D + ownship silhouettes + traffic cartouche. */
(function () {
  "use strict";

  var diag = document.getElementById("diag");
  var map = null;
  var follow = true;
  var currentThemeId = "dark-tactical";
  var currentProviderId = "geolibre";
  var currentPitch = 0;
  var styleRestorePending = false;
  var altitudeProjectionPending = false;

  var FLIGHTPLAN_SOURCE = "flightplan";
  var FLIGHTPLAN_LAYER = "flightplan-line";
  var WAYPOINTS_SOURCE = "waypoints";
  var WAYPOINTS_CIRCLE_LAYER = "waypoints-circle";
  var WAYPOINTS_LABEL_LAYER = "waypoints-label";
  var TRAFFIC_SOURCE = "traffic";
  var TRAFFIC_GROUND_SOURCE = "traffic-ground";
  var TRAFFIC_STEMS_SOURCE = "traffic-stems";
  var TRAFFIC_SYMBOL_LAYER = "traffic-symbol";
  var TRAFFIC_LABEL_LAYER = "traffic-label";
  var TRAFFIC_GROUND_LAYER = "traffic-ground";
  var TRAFFIC_STEMS_LAYER = "traffic-stems";
  var WEATHER_SOURCE = "weather";
  var WEATHER_FILL_LAYER = "weather-fill";
  var WEATHER_LINE_LAYER = "weather-line";
  var WEATHER_CIRCLE_LAYER = "weather-circle";
  var AIRSPACES_SOURCE = "airspaces";
  var AIRSPACES_FILL_LAYER = "airspaces-fill";
  var AIRSPACES_LINE_LAYER = "airspaces-line";
  var NAVIGATION_SOURCE = "navigation";
  var NAVIGATION_CIRCLE_LAYER = "navigation-circle";
  var NAVIGATION_LABEL_LAYER = "navigation-label";
  var TRAIL_LAYER = "trail-line";
  var TRAIL_SOURCE = "trail";
  var OWNSHIP_SOURCE = "ownship";
  var OWNSHIP_GROUND_SOURCE = "ownship-ground";
  var OWNSHIP_STEMS_SOURCE = "ownship-stems";
  var OWNSHIP_SYMBOL_LAYER = "ownship-symbol";
  var OWNSHIP_GROUND_LAYER = "ownship-ground";
  var OWNSHIP_STEMS_LAYER = "ownship-stems";
  var TERRAIN_SOURCE_ID = "mfd-terrain";
  var HILLSHADE_LAYER_ID = "mfd-hillshade";
  var BUILDING_3D_LAYER_ID = "building-3d";
  var OPENMAPTILES_SOURCE_ID = "openmaptiles";
  var TERRAIN_TILES_URL = "https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png";
  var TERRAIN_EXAGGERATION = 1.15;
  var PITCH_MIN = 0;
  var PITCH_MAX = 60;
  var PITCH_STEP = 5;
  var ALTITUDE_MIN_PITCH_DEG = 2;
  var ALTITUDE_REF_FT = 40000;
  var ALTITUDE_MAX_OFFSET_PX = 220;

  /* OpenFreeMap / GeoLibre-compatible styles. */
  var GEOLIBRE_STYLE_URLS = {
    liberty: "https://tiles.openfreemap.org/styles/liberty",
    dark: "https://tiles.openfreemap.org/styles/dark",
    positron: "https://tiles.openfreemap.org/styles/positron"
  };
  /* MFD theme ids → GeoLibre/OFM style (public ids preserved). */
  var THEME_STYLE_URLS = {
    light: GEOLIBRE_STYLE_URLS.positron,
    dark: GEOLIBRE_STYLE_URLS.dark,
    aviation: GEOLIBRE_STYLE_URLS.liberty,
    "dark-tactical": GEOLIBRE_STYLE_URLS.dark,
    satellite: GEOLIBRE_STYLE_URLS.dark
  };
  var BUILDING_3D_COLORS = {
    light: "rgb(234, 234, 229)",
    dark: "rgb(40, 40, 45)",
    aviation: "hsl(35,8%,85%)",
    "dark-tactical": "#3a3a3a"
  };
  var DARK_THEMES = { dark: true, "dark-tactical": true, satellite: true };
  var SATELLITE_SOURCE = "mfd-ign-ortho";
  var SATELLITE_LAYER = "mfd-satellite";
  var SATELLITE_TILES = "https://data.geopf.fr/wmts?SERVICE=WMTS&REQUEST=GetTile&VERSION=1.0.0" +
    "&LAYER=ORTHOIMAGERY.ORTHOPHOTOS&STYLE=normal&TILEMATRIXSET=PM" +
    "&FORMAT=image/jpeg&TILEMATRIX={z}&TILEROW={y}&TILECOL={x}";
  var SATELLITE_ATTRIBUTION = '<a href="https://geoservices.ign.fr/">© IGN — Orthophotographie · Géoplateforme (Licence Ouverte 2.0)</a>';
  var scalePending = false;
  var LABEL_TEXT_FONT = ["Noto Sans Regular"];
  var ICON_AIRPLANE = "mfd-ownship-airplane";
  var ICON_HELICOPTER = "mfd-ownship-helicopter";
  var ICON_TRAFFIC = "mfd-traffic-airplane";
  var aircraftImages = new Map();
  var aircraftPending = new Set();
  var aircraftFailed = new Set();

  var cache = {
    trail: null,
    trailVisible: true,
    flightPlan: null,
    flightPlanVisible: true,
    waypoints: null,
    waypointsVisible: true,
    traffic: null,
    trafficVisible: true,
    weather: null,
    weatherVisible: true,
    airspaces: null,
    airspacesVisible: true,
    navigation: null,
    navigationVisible: true,
    ownship: null,
    trailColor: "#5ec8ff",
    ownshipFill: "#3cff9a"
  };

  function setDiag(text) {
    if (diag) {
      diag.textContent = text;
    }
  }

  function classifyMapError(detail) {
    var msg = String(detail || "unknown");
    var lower = msg.toLowerCase();
    if (lower.indexOf("glyphs") >= 0 || lower.indexOf("text-field") >= 0) {
      return "Style invalid (glyphs / text-field): " + msg;
    }
    if (lower.indexOf("style") >= 0 && (lower.indexOf("invalid") >= 0 || lower.indexOf("parse") >= 0)) {
      return "Style invalid: " + msg;
    }
    if (lower.indexOf("failed to load") >= 0 || lower.indexOf("404") >= 0 || lower.indexOf("not found") >= 0) {
      return "Style or asset missing: " + msg;
    }
    if (lower.indexOf("tile") >= 0 || lower.indexOf("network") >= 0 || lower.indexOf("fetch") >= 0) {
      return "Provider inaccessible: " + msg;
    }
    if (typeof navigator !== "undefined" && navigator.onLine === false) {
      return "Provider inaccessible (offline): " + msg;
    }
    return "MapLibre error: " + msg;
  }

  function post(msg) {
    try {
      if (window.chrome && chrome.webview && chrome.webview.postMessage) {
        chrome.webview.postMessage(typeof msg === "string" ? msg : JSON.stringify(msg));
      }
    } catch (e) {
      /* ignore */
    }
  }

  function emptyCollection() {
    return { type: "FeatureCollection", features: [] };
  }

  function resolveStyleUrl(themeId) {
    return THEME_STYLE_URLS[themeId] || GEOLIBRE_STYLE_URLS.dark;
  }

  function altitudeOffsetYPx(altitudeFt, pitchDeg, zoom) {
    if (!(altitudeFt > 0)) {
      return 0;
    }
    var pitch = isFinite(pitchDeg) ? pitchDeg : 0;
    if (pitch < ALTITUDE_MIN_PITCH_DEG) {
      return 0;
    }
    var pitchFactor = Math.sin((pitch * Math.PI) / 180);
    if (pitchFactor < 0.03) {
      return 0;
    }
    var t = Math.min(1, Math.sqrt(altitudeFt / ALTITUDE_REF_FT));
    var zoomFactor = Math.min(1.35, Math.max(0.5, (zoom - 7) / 8));
    return -Math.round(t * pitchFactor * zoomFactor * ALTITUDE_MAX_OFFSET_PX);
  }

  function elevatedLngLat(lon, lat, altitudeFt, pitchDeg, zoom) {
    var offsetPx = -altitudeOffsetYPx(altitudeFt, pitchDeg, zoom);
    if (offsetPx < 2 || !map) {
      return [lon, lat];
    }
    var ground = map.project([lon, lat]);
    if (!isFinite(ground.x) || !isFinite(ground.y)) {
      return [lon, lat];
    }
    var elevated = map.unproject([ground.x, ground.y - offsetPx]);
    if (!isFinite(elevated.lng) || !isFinite(elevated.lat)) {
      return [lon, lat];
    }
    return [elevated.lng, elevated.lat];
  }

  function drawSilhouetteCanvas(kind, color) {
    var size = 96;
    var canvas = document.createElement("canvas");
    canvas.width = size;
    canvas.height = size;
    var ctx = canvas.getContext("2d");
    if (!ctx) {
      return null;
    }
    var cx = size / 2;
    var cy = size / 2;
    var s = 28;
    ctx.translate(cx, cy);
    ctx.fillStyle = color;
    ctx.strokeStyle = color;
    ctx.lineWidth = 2.5;
    ctx.lineJoin = "round";
    ctx.lineCap = "round";
    if (kind === "helicopter") {
      ctx.beginPath();
      ctx.ellipse(0, 4, s * 0.28, s * 0.42, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.beginPath();
      ctx.moveTo(-s * 0.85, -s * 0.05);
      ctx.lineTo(s * 0.85, -s * 0.05);
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(0, -s * 0.05);
      ctx.lineTo(0, -s * 0.55);
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(-s * 0.35, -s * 0.55);
      ctx.lineTo(s * 0.35, -s * 0.55);
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(0, s * 0.35);
      ctx.lineTo(s * 0.45, s * 0.55);
      ctx.stroke();
    } else {
      ctx.beginPath();
      ctx.moveTo(0, -s);
      ctx.lineTo(s * 0.22, -s * 0.15);
      ctx.lineTo(s * 0.22, s * 0.35);
      ctx.lineTo(0, s * 0.55);
      ctx.lineTo(-s * 0.22, s * 0.35);
      ctx.lineTo(-s * 0.22, -s * 0.15);
      ctx.closePath();
      ctx.fill();
      ctx.beginPath();
      ctx.moveTo(-s * 0.95, 0);
      ctx.lineTo(s * 0.95, 0);
      ctx.lineTo(s * 0.55, s * 0.12);
      ctx.lineTo(-s * 0.55, s * 0.12);
      ctx.closePath();
      ctx.fill();
      ctx.beginPath();
      ctx.moveTo(-s * 0.28, s * 0.35);
      ctx.lineTo(s * 0.28, s * 0.35);
      ctx.lineTo(0, s * 0.7);
      ctx.closePath();
      ctx.fill();
    }
    return ctx.getImageData(0, 0, size, size);
  }

  function registerSilhouetteIcons() {
    if (!map) {
      return;
    }
    var specs = [
      { id: ICON_AIRPLANE, kind: "airplane", color: cache.ownshipFill || "#3cff9a" },
      { id: ICON_HELICOPTER, kind: "helicopter", color: cache.ownshipFill || "#3cff9a" },
      { id: ICON_TRAFFIC, kind: "airplane", color: "#ff7a45" }
    ];
    for (var i = 0; i < specs.length; i++) {
      var spec = specs[i];
      if (map.hasImage(spec.id)) {
        try {
          map.removeImage(spec.id);
        } catch (e) {
          /* ignore */
        }
      }
      var imageData = drawSilhouetteCanvas(spec.kind, spec.color);
      if (imageData) {
        map.addImage(spec.id, imageData, { pixelRatio: 2 });
      }
    }
  }

  // Decode and normalize each local SVG only once, then reuse the WebGL sprite.
  var iconOptions = {title:null, overrideId:null, ownship:100, traffic:100};

  function updateIconSizes() {
    if (map.getLayer(OWNSHIP_SYMBOL_LAYER))
      map.setLayoutProperty(OWNSHIP_SYMBOL_LAYER,"icon-size",0.72 * (iconOptions.ownship / 100));
    if (map.getLayer(TRAFFIC_SYMBOL_LAYER))
      map.setLayoutProperty(TRAFFIC_SYMBOL_LAYER,"icon-size",0.55 * (iconOptions.traffic / 100));
  }

  function applyIconOptions(msg) {
    if (![msg.ownship,msg.traffic].every(function(n){return Number.isInteger(n) && n>=50 && n<=200;})) return;
    var replace = iconOptions.overrideId !== msg.overrideId || iconOptions.title !== msg.title;
    iconOptions=msg;
    updateIconSizes();
    if (replace && cache.ownship) applyOwnshipInternal(cache.ownship);
  }

  function aircraftIcon(identity, traffic, fallback) {
    if (!window.MfdAircraftIcons) return fallback;
    var icons = window.MfdAircraftIcons;
    var manual = !traffic && iconOptions.title && iconOptions.title === identity.title && iconOptions.overrideId;
    var resolved = manual && icons.select ? icons.select(identity,manual) : icons.resolve(identity);
    if (!resolved.src) return traffic ? fallback : ICON_HELICOPTER;
    var color = traffic ? "#ff7a45" : (cache.ownshipFill || "#3cff9a");
    var id = "mfd-aircraft-" + resolved.id + "-" + color.replace(/[^a-zA-Z0-9]/g, "");
    if (map.hasImage(id)) return id;
    if (aircraftImages.has(id)) {
      try { map.addImage(id, aircraftImages.get(id), {pixelRatio:2}); return id; }
      catch (e) { return fallback; }
    }
    if (aircraftPending.has(id) || aircraftFailed.has(id)) return fallback;
    aircraftPending.add(id);
    var image = new Image();
    image.onload = function () {
      try {
        var source = document.createElement("canvas");
        source.width=256; source.height=256;
        var ctx=source.getContext("2d", {willReadFrequently:true});
        ctx.drawImage(image,0,0,256,256);
        var pixels=ctx.getImageData(0,0,256,256).data;
        var l=256,t=256,r=-1,b=-1;
        for(var y=0;y<256;y++) for(var x=0;x<256;x++) {
          if(pixels[(y*256+x)*4+3]>16){l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y);}
        }
        if(r<l || b<t) throw new Error("empty aircraft icon");
        var canvas=document.createElement("canvas"); canvas.width=96; canvas.height=96;
        var out=canvas.getContext("2d");
        var w=r-l+1,h=b-t+1,scale=76/Math.max(w,h);
        out.drawImage(source,l,t,w,h,(96-w*scale)/2,(96-h*scale)/2,w*scale,h*scale);
        out.globalCompositeOperation="source-in"; out.fillStyle=color; out.fillRect(0,0,96,96);
        aircraftImages.set(id,out.getImageData(0,0,96,96));
      } catch(e) { aircraftFailed.add(id); }
      aircraftPending.delete(id);
      scheduleAltitudeProjection();
    };
    image.onerror=function(){aircraftPending.delete(id);aircraftFailed.add(id);};
    image.src=resolved.src;
    return fallback;
  }

  function ensureTerrain() {
    if (!map) {
      return;
    }
    if (!map.getSource(TERRAIN_SOURCE_ID)) {
      map.addSource(TERRAIN_SOURCE_ID, {
        type: "raster-dem",
        tiles: [TERRAIN_TILES_URL],
        tileSize: 256,
        encoding: "terrarium",
        maxzoom: 15,
        attribution: "Terrain © Mapzen / AWS"
      });
    }
    if (currentThemeId !== "satellite" && !map.getLayer(HILLSHADE_LAYER_ID)) {
      var dark = !!DARK_THEMES[currentThemeId];
      var beforeId = firstBusinessLayerId();
      map.addLayer({
        id: HILLSHADE_LAYER_ID,
        type: "hillshade",
        source: TERRAIN_SOURCE_ID,
        paint: {
          "hillshade-exaggeration": dark ? 0.55 : 0.4,
          "hillshade-shadow-color": dark ? "#000000" : "#473b24",
          "hillshade-highlight-color": dark ? "#9aa4b0" : "#fff7eb",
          "hillshade-accent-color": dark ? "#2a3038" : "#6b5a3a",
          "hillshade-illumination-direction": 315,
          "hillshade-illumination-anchor": "map"
        }
      }, beforeId);
    }
    if (typeof map.setTerrain === "function") {
      map.setTerrain({ source: TERRAIN_SOURCE_ID, exaggeration: TERRAIN_EXAGGERATION });
    }
  }

  function ensureBuildings() {
    if (!map || !map.getSource(OPENMAPTILES_SOURCE_ID)) {
      return;
    }
    var color = BUILDING_3D_COLORS[currentThemeId] || BUILDING_3D_COLORS["dark-tactical"];
    if (map.getLayer(BUILDING_3D_LAYER_ID)) {
      map.setPaintProperty(BUILDING_3D_LAYER_ID, "fill-extrusion-color", color);
      return;
    }
    if (map.getLayer("building") && typeof map.setLayerZoomRange === "function") {
      map.setLayerZoomRange("building", 0, 14);
    }
    map.addLayer({
      id: BUILDING_3D_LAYER_ID,
      type: "fill-extrusion",
      source: OPENMAPTILES_SOURCE_ID,
      "source-layer": "building",
      minzoom: 14,
      filter: ["match", ["geometry-type"], ["Polygon", "MultiPolygon"], true, false],
      paint: {
        "fill-extrusion-base": ["get", "render_min_height"],
        "fill-extrusion-height": ["get", "render_height"],
        "fill-extrusion-color": color,
        "fill-extrusion-opacity": 0.8
      }
    }, firstBusinessLayerId());
  }

  function firstBusinessLayerId() {
    var ids = [
      WEATHER_FILL_LAYER,
      AIRSPACES_FILL_LAYER,
      FLIGHTPLAN_LAYER,
      TRAIL_LAYER,
      TRAFFIC_STEMS_LAYER,
      OWNSHIP_STEMS_LAYER
    ];
    for (var i = 0; i < ids.length; i++) {
      if (map.getLayer(ids[i])) {
        return ids[i];
      }
    }
    return undefined;
  }

  function setLayerVisibility(layerId, visible) {
    if (!map || !map.getLayer(layerId)) {
      return;
    }
    map.setLayoutProperty(layerId, "visibility", visible ? "visible" : "none");
  }

  function ensureGeoJsonSource(id) {
    if (!map.getSource(id)) {
      map.addSource(id, { type: "geojson", data: emptyCollection() });
    }
  }

  function ensureBusinessLayers() {
    if (!map) {
      return;
    }
    ensureGeoJsonSource(WEATHER_SOURCE);
    ensureGeoJsonSource(AIRSPACES_SOURCE);
    ensureGeoJsonSource(FLIGHTPLAN_SOURCE);
    ensureGeoJsonSource(WAYPOINTS_SOURCE);
    ensureGeoJsonSource(TRAIL_SOURCE);
    ensureGeoJsonSource(TRAFFIC_SOURCE);
    ensureGeoJsonSource(TRAFFIC_GROUND_SOURCE);
    ensureGeoJsonSource(TRAFFIC_STEMS_SOURCE);
    ensureGeoJsonSource(NAVIGATION_SOURCE);
    ensureGeoJsonSource(OWNSHIP_SOURCE);
    ensureGeoJsonSource(OWNSHIP_GROUND_SOURCE);
    ensureGeoJsonSource(OWNSHIP_STEMS_SOURCE);

    if (!map.getLayer(WEATHER_FILL_LAYER)) {
      map.addLayer({
        id: WEATHER_FILL_LAYER,
        type: "fill",
        source: WEATHER_SOURCE,
        filter: ["==", ["geometry-type"], "Polygon"],
        layout: { visibility: "visible" },
        paint: { "fill-color": "#4aa3ff", "fill-opacity": 0.28 }
      });
    }
    if (!map.getLayer(WEATHER_LINE_LAYER)) {
      map.addLayer({
        id: WEATHER_LINE_LAYER,
        type: "line",
        source: WEATHER_SOURCE,
        filter: ["in", ["geometry-type"], ["literal", ["LineString", "Polygon"]]],
        layout: { "line-join": "round", "line-cap": "round", visibility: "visible" },
        paint: { "line-color": "#7ec0ff", "line-width": 1.5, "line-opacity": 0.85 }
      });
    }
    if (!map.getLayer(WEATHER_CIRCLE_LAYER)) {
      map.addLayer({
        id: WEATHER_CIRCLE_LAYER,
        type: "circle",
        source: WEATHER_SOURCE,
        filter: ["==", ["geometry-type"], "Point"],
        layout: { visibility: "visible" },
        paint: {
          "circle-radius": 5,
          "circle-color": "#4aa3ff",
          "circle-stroke-width": 1.25,
          "circle-stroke-color": "#041018"
        }
      });
    }
    if (!map.getLayer(AIRSPACES_FILL_LAYER)) {
      map.addLayer({
        id: AIRSPACES_FILL_LAYER,
        type: "fill",
        source: AIRSPACES_SOURCE,
        filter: ["==", ["geometry-type"], "Polygon"],
        layout: { visibility: "visible" },
        paint: { "fill-color": "#c9a227", "fill-opacity": 0.18 }
      });
    }
    if (!map.getLayer(AIRSPACES_LINE_LAYER)) {
      map.addLayer({
        id: AIRSPACES_LINE_LAYER,
        type: "line",
        source: AIRSPACES_SOURCE,
        filter: ["in", ["geometry-type"], ["literal", ["LineString", "Polygon"]]],
        layout: { "line-join": "round", "line-cap": "round", visibility: "visible" },
        paint: { "line-color": "#e0c35a", "line-width": 1.5, "line-opacity": 0.9 }
      });
    }
    if (!map.getLayer(FLIGHTPLAN_LAYER)) {
      map.addLayer({
        id: FLIGHTPLAN_LAYER,
        type: "line",
        source: FLIGHTPLAN_SOURCE,
        layout: { "line-join": "round", "line-cap": "round", visibility: "visible" },
        paint: {
          "line-color": "#ffd24a",
          "line-width": 2.5,
          "line-opacity": 0.95,
          "line-dasharray": [2, 1.5]
        }
      });
    }
    if (!map.getLayer(WAYPOINTS_CIRCLE_LAYER)) {
      map.addLayer({
        id: WAYPOINTS_CIRCLE_LAYER,
        type: "circle",
        source: WAYPOINTS_SOURCE,
        layout: { visibility: "visible" },
        paint: {
          "circle-radius": 5,
          "circle-color": "#ffd24a",
          "circle-stroke-width": 1.5,
          "circle-stroke-color": "#1a1400"
        }
      });
    }
    if (!map.getLayer(WAYPOINTS_LABEL_LAYER)) {
      map.addLayer({
        id: WAYPOINTS_LABEL_LAYER,
        type: "symbol",
        source: WAYPOINTS_SOURCE,
        layout: {
          "text-field": ["coalesce", ["get", "name"], ""],
          "text-font": LABEL_TEXT_FONT,
          "text-size": 11,
          "text-offset": [0, 1.2],
          "text-anchor": "top",
          visibility: "visible"
        },
        paint: { "text-color": "#ffe9a0", "text-halo-color": "#1a1400", "text-halo-width": 1 }
      });
    }
    if (!map.getLayer(TRAIL_LAYER)) {
      map.addLayer({
        id: TRAIL_LAYER,
        type: "line",
        source: TRAIL_SOURCE,
        layout: { "line-join": "round", "line-cap": "round", visibility: "visible" },
        paint: { "line-color": cache.trailColor || "#5ec8ff", "line-width": 2.5, "line-opacity": 0.9 }
      });
    } else if (cache.trailColor) {
      map.setPaintProperty(TRAIL_LAYER, "line-color", cache.trailColor);
    }
    if (!map.getLayer(TRAFFIC_STEMS_LAYER)) {
      map.addLayer({
        id: TRAFFIC_STEMS_LAYER,
        type: "line",
        source: TRAFFIC_STEMS_SOURCE,
        layout: { visibility: "visible" },
        paint: { "line-color": "#ff9a6a", "line-width": 1.25, "line-opacity": 0.75 }
      });
    }
    if (!map.getLayer(TRAFFIC_GROUND_LAYER)) {
      map.addLayer({
        id: TRAFFIC_GROUND_LAYER,
        type: "circle",
        source: TRAFFIC_GROUND_SOURCE,
        layout: { visibility: "visible" },
        paint: {
          "circle-radius": 3,
          "circle-color": "#ff7a45",
          "circle-opacity": 0.55,
          "circle-stroke-width": 1,
          "circle-stroke-color": "#1a0a00"
        }
      });
    }
    if (!map.getLayer(TRAFFIC_SYMBOL_LAYER)) {
      map.addLayer({
        id: TRAFFIC_SYMBOL_LAYER,
        type: "symbol",
        source: TRAFFIC_SOURCE,
        layout: {
          "icon-image": ["coalesce", ["get", "aircraftIcon"], ICON_TRAFFIC],
          "icon-size": 0.55,
          "icon-allow-overlap": true,
          "icon-ignore-placement": true,
          "icon-rotate": ["coalesce", ["get", "heading"], 0],
          "icon-rotation-alignment": "map",
          "icon-pitch-alignment": "viewport",
          visibility: "visible"
        }
      });
    }
    if (!map.getLayer(TRAFFIC_LABEL_LAYER)) {
      map.addLayer({
        id: TRAFFIC_LABEL_LAYER,
        type: "symbol",
        source: TRAFFIC_SOURCE,
        layout: {
          "text-field": ["coalesce", ["get", "label"], ""],
          "text-font": LABEL_TEXT_FONT,
          "text-size": 11,
          "text-offset": [0, 1.55],
          "text-anchor": "top",
          "text-allow-overlap": false,
          visibility: "visible"
        },
        paint: { "text-color": "#ffd0b8", "text-halo-color": "#1a0a00", "text-halo-width": 1.25 }
      });
    }
    ensureNavigationSymbols();
    if (!map.getLayer(NAVIGATION_CIRCLE_LAYER)) {
      map.addLayer({
        id: NAVIGATION_CIRCLE_LAYER,
        type: "symbol",
        source: NAVIGATION_SOURCE,
        filter: ["==", ["geometry-type"], "Point"],
        layout: {
          "icon-image": ["match", ["get", "aidKind"],
            "Vor", "mfd-nav-vor", "VorDme", "mfd-nav-vordme",
            "Ndb", "mfd-nav-ndb", "Tacan", "mfd-nav-tacan",
            "Vortac", "mfd-nav-vortac", "mfd-nav-generic"],
          "icon-size": 1,
          "icon-allow-overlap": false,
          visibility: "visible"
        }
      });
    }
    if (!map.getLayer(NAVIGATION_LABEL_LAYER)) {
      map.addLayer({
        id: NAVIGATION_LABEL_LAYER,
        type: "symbol",
        source: NAVIGATION_SOURCE,
        layout: {
          "text-field": ["coalesce", ["get", "name"], ["get", "id"], ""],
          "text-font": LABEL_TEXT_FONT,
          "text-size": 11,
          "text-offset": [0, 1.2],
          "text-anchor": "top",
          visibility: "visible"
        },
        paint: { "text-color": "#cfe8ff", "text-halo-color": "#041018", "text-halo-width": 1 }
      });
    }
    if (!map.getLayer(OWNSHIP_STEMS_LAYER)) {
      map.addLayer({
        id: OWNSHIP_STEMS_LAYER,
        type: "line",
        source: OWNSHIP_STEMS_SOURCE,
        layout: { visibility: "visible" },
        paint: { "line-color": cache.ownshipFill || "#3cff9a", "line-width": 1.5, "line-opacity": 0.85 }
      });
    }
    if (!map.getLayer(OWNSHIP_GROUND_LAYER)) {
      map.addLayer({
        id: OWNSHIP_GROUND_LAYER,
        type: "circle",
        source: OWNSHIP_GROUND_SOURCE,
        layout: { visibility: "visible" },
        paint: {
          "circle-radius": 3.5,
          "circle-color": cache.ownshipFill || "#3cff9a",
          "circle-opacity": 0.55,
          "circle-stroke-width": 1,
          "circle-stroke-color": "#04140c"
        }
      });
    }
    if (!map.getLayer(OWNSHIP_SYMBOL_LAYER)) {
      map.addLayer({
        id: OWNSHIP_SYMBOL_LAYER,
        type: "symbol",
        source: OWNSHIP_SOURCE,
        layout: {
          "icon-image": ["coalesce", ["get", "aircraftIcon"], ["match", ["get", "silhouette"], "helicopter", ICON_HELICOPTER, ICON_AIRPLANE]],
          "icon-size": 0.72,
          "icon-allow-overlap": true,
          "icon-ignore-placement": true,
          "icon-rotate": ["coalesce", ["get", "heading"], 0],
          "icon-rotation-alignment": "map",
          "icon-pitch-alignment": "viewport",
          visibility: "visible"
        }
      });
    }
  }

  function reinjectCachedData() {
    var src;
    if (cache.trail && (src = map.getSource(TRAIL_SOURCE))) {
      src.setData(cache.trail);
    }
    setLayerVisibility(TRAIL_LAYER, cache.trailVisible !== false);
    if (cache.flightPlan && (src = map.getSource(FLIGHTPLAN_SOURCE))) {
      src.setData(cache.flightPlan);
    }
    setLayerVisibility(FLIGHTPLAN_LAYER, cache.flightPlanVisible !== false);
    if (cache.waypoints && (src = map.getSource(WAYPOINTS_SOURCE))) {
      src.setData(cache.waypoints);
    }
    setLayerVisibility(WAYPOINTS_CIRCLE_LAYER, cache.waypointsVisible !== false);
    setLayerVisibility(WAYPOINTS_LABEL_LAYER, cache.waypointsVisible !== false);
    if (cache.weather && (src = map.getSource(WEATHER_SOURCE))) {
      src.setData(cache.weather);
    }
    setLayerVisibility(WEATHER_FILL_LAYER, cache.weatherVisible !== false);
    setLayerVisibility(WEATHER_LINE_LAYER, cache.weatherVisible !== false);
    setLayerVisibility(WEATHER_CIRCLE_LAYER, cache.weatherVisible !== false);
    if (cache.airspaces && (src = map.getSource(AIRSPACES_SOURCE))) {
      src.setData(cache.airspaces);
    }
    setLayerVisibility(AIRSPACES_FILL_LAYER, cache.airspacesVisible !== false);
    setLayerVisibility(AIRSPACES_LINE_LAYER, cache.airspacesVisible !== false);
    if (cache.navigation && (src = map.getSource(NAVIGATION_SOURCE))) {
      src.setData(cache.navigation);
    }
    setLayerVisibility(NAVIGATION_CIRCLE_LAYER, cache.navigationVisible !== false);
    setLayerVisibility(NAVIGATION_LABEL_LAYER, cache.navigationVisible !== false);
    if (cache.traffic) {
      applyTrafficCollection(cache.traffic, cache.trafficVisible !== false);
    }
    if (cache.ownship) {
      applyOwnshipInternal(cache.ownship);
    }
  }

  // Original schematic symbols, not a certified aeronautical chart.
  function ensureNavigationSymbols() {
    var shapes = {
      "vor": [[12,2],[21,7],[21,17],[12,22],[3,17],[3,7],[12,2]],
      "vordme": [[12,2],[21,7],[21,17],[12,22],[3,17],[3,7],[12,2],[12,9],[15,12],[12,15],[9,12],[12,9]],
      "tacan": [[12,2],[22,20],[2,20],[12,2],[12,9],[12,16]],
      "vortac": [[12,2],[21,7],[21,17],[12,22],[3,17],[3,7],[12,2],[12,7],[17,17],[7,17],[12,7]],
      "ndb": [], "generic": []
    };
    Object.keys(shapes).forEach(function(kind) {
      var id="mfd-nav-"+kind;
      if (map.hasImage(id)) return;
      var pixels=new Uint8Array(24*24*4), points=shapes[kind];
      function lineDistance(x,y,a,b) {
        var dx=b[0]-a[0],dy=b[1]-a[1];
        var t=Math.max(0,Math.min(1,((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy||1)));
        return Math.hypot(x-a[0]-t*dx,y-a[1]-t*dy);
      }
      for (var y=0;y<24;y++) for (var x=0;x<24;x++) {
        var d=Infinity, r=Math.hypot(x-11.5,y-11.5);
        if(kind==="ndb") d=Math.min(Math.abs(r-9),Math.abs(r-5),r);
        else if(kind==="generic") d=Math.abs(r-8);
        else for(var j=1;j<points.length;j++) d=Math.min(d,lineDistance(x,y,points[j-1],points[j]));
        if(d>2.2) continue;
        var i=(y*24+x)*4;
        if(d<=1.05) { pixels[i]=154; pixels[i+1]=209; pixels[i+2]=255; }
        else { pixels[i]=4; pixels[i+1]=16; pixels[i+2]=24; }
        pixels[i+3]=255;
      }
      map.addImage(id,{width:24,height:24,data:pixels},{pixelRatio:2});
    });
  }

  var symbolIntensity = 1;
  function applyDisplaySymbols(msg) {
    if (msg && Number.isFinite(msg.opacity)) {
      symbolIntensity = Math.max(0.25, Math.min(1, msg.opacity));
    }
    if (!map) return;
    [OWNSHIP_SYMBOL_LAYER, TRAFFIC_SYMBOL_LAYER, NAVIGATION_CIRCLE_LAYER].forEach(function (id) {
      if (map.getLayer(id)) map.setPaintProperty(id, "icon-opacity", symbolIntensity);
    });
    if (map.getLayer(FLIGHTPLAN_LAYER)) map.setPaintProperty(FLIGHTPLAN_LAYER, "line-opacity", 0.95 * symbolIntensity);
    if (map.getLayer(WAYPOINTS_CIRCLE_LAYER)) {
      map.setPaintProperty(WAYPOINTS_CIRCLE_LAYER, "circle-opacity", symbolIntensity);
      map.setPaintProperty(WAYPOINTS_CIRCLE_LAYER, "circle-stroke-opacity", symbolIntensity);
    }
    [WAYPOINTS_LABEL_LAYER, TRAFFIC_LABEL_LAYER, NAVIGATION_LABEL_LAYER].forEach(function (id) {
      if (map.getLayer(id)) map.setPaintProperty(id, "text-opacity", symbolIntensity);
    });
  }

  // Only provider layers, before adding any aircraft or airspace layers.
  // Leave unsupported types, patterns, sprite icons and label layout intact.
  function applyTacticalPalette() {
    if (currentThemeId !== "dark-tactical" || typeof map.getStyle !== "function") return;
    var style = map.getStyle() || {};
    var changed = 0;
    (style.layers || []).forEach(function (layer) {
      var source = (style.sources || {})[layer.source];
      if (layer.type !== "background" && (!source || source.type !== "vector")) return;
      var key = (layer["source-layer"] + " " + layer.id).toLowerCase();
      var water = /water|ocean|lake|river|sea\b/.test(key);
      var important = /motorway|trunk|primary|runway|aeroway|airport|boundary|admin|city|capital|country/.test(key);
      var paint = layer.paint || {};
      function color(property, value) {
        try {
          map.setPaintProperty(layer.id, property, value);
          changed++;
        } catch (error) {
          console.warn("TACTICAL retained provider paint", layer.id, property, error);
        }
      }
      switch (layer.type) {
        case "background":
          if (!paint["background-pattern"]) color("background-color", "#10150f");
          break;
        case "fill":
          if (paint["fill-pattern"]) break;
          color("fill-color", water ? "#061b26" : /park|forest|wood|landcover/.test(key) ?
            "#1b2919" : /building|residential|industrial/.test(key) ? "#303629" : "#161e13");
          if (paint["fill-outline-color"]) color("fill-outline-color", water ? "#345660" : "#394431");
          break;
        case "line":
          if (paint["line-pattern"] || paint["line-gradient"]) break;
          color("line-color", water ? "#365965" : /casing|outline/.test(key) ? "#0e130d" :
            important ? "#808354" : /contour|terrain/.test(key) ? "#586044" : "#404b34");
          break;
        case "symbol":
          if (!layer.layout || !layer.layout["text-field"]) break;
          color("text-color", water ? "#86aeb2" : important ? "#d1d8aa" : "#909e7d");
          color("text-halo-color", "#080e09");
          break;
      }
    });
    if (!changed) console.warn("TACTICAL: no compatible vector layers, using original style");
  }

  var deferredUpdates = new Map();

  // Keep the vector basemap below orthophotography, with labels and buildings above.
  // Limit this first implementation to metropolitan France and Corsica; no world imagery claim.
  function ensureSatellite() {
    if (!map || currentThemeId !== "satellite") return;
    if (!map.getSource(SATELLITE_SOURCE)) {
      map.addSource(SATELLITE_SOURCE, {
        type: "raster", tiles: [SATELLITE_TILES], tileSize: 256, minzoom: 6, maxzoom: 19,
        bounds: [-5.6, 41, 10, 51.6], attribution: SATELLITE_ATTRIBUTION
      });
    }
    if (!map.getLayer(SATELLITE_LAYER)) {
      var layers = (map.getStyle().layers || []).slice();
      map.addLayer({ id: SATELLITE_LAYER, type: "raster", source: SATELLITE_SOURCE,
        minzoom: 6, paint: { "raster-fade-duration": 0 } });
      if (typeof map.moveLayer === "function") {
        layers.forEach(function (layer) {
          if (layer.type === "symbol" || layer.type === "fill-extrusion" || /building/i.test(layer.id)) {
            map.moveLayer(layer.id);
          }
        });
      }
    }
  }

  // Local scale in NM; choose a 1/2/5 distance and solve its displayed length.
  // Unproject the actual screen row (including pitch, latitude and bearing).
  function calculateNmScale(distanceAtWidth, maxWidth) {
    var maxNm = distanceAtWidth(maxWidth);
    if (!Number.isFinite(maxNm) || maxNm <= 0) return null;
    var magnitude = Math.pow(10, Math.floor(Math.log10(maxNm)));
    var nice = [5, 2, 1].map(function (n) { return n * magnitude; })
      .find(function (n) { return n <= maxNm; });
    if (!(nice > 0)) return null;
    var lo = 0, hi = maxWidth;
    for (var i = 0; i < 12; i++) {
      var mid = (lo + hi) / 2;
      var d = distanceAtWidth(mid);
      if (!Number.isFinite(d)) return null;
      if (d < nice) lo = mid; else hi = mid;
    }
    return { nm: nice, width: (lo + hi) / 2 };
  }

  function updateNmScale() {
    scalePending = false;
    var el = document.getElementById("nm-scale");
    var line = document.getElementById("nm-scale-line");
    var label = document.getElementById("nm-scale-label");
    if (!el || !line || !label || !map) return;
    try {
      el.dataset.light = currentThemeId === "light";
      el.hidden = false;
      el.style.visibility = "hidden";
      line.style.width = "120px";
      var rect = line.getBoundingClientRect();
      var canvas = map.getCanvas().getBoundingClientRect();
      var x = rect.right - canvas.left;
      var y = rect.bottom - canvas.top;
      var maxWidth = Math.min(120, x - 8);
      if (maxWidth < 24 || y < 0 || y > canvas.height || x > canvas.width) {
        el.hidden = true; return;
      }
      var right = map.unproject([x, y]);
      var scale = calculateNmScale(function (width) {
        return map.unproject([x - width, y]).distanceTo(right) / 1852;
      }, maxWidth);
      if (!scale || scale.width < 1) { el.hidden = true; return; }
      label.textContent = Number(scale.nm.toPrecision(3)).toString() + " NM";
      line.style.width = scale.width + "px";
      el.style.visibility = "visible";
    } catch (_) {
      el.hidden = true;
    }
  }

  function scheduleNmScale() {
    if (scalePending || !document.getElementById("nm-scale")) return;
    scalePending = true;
    window.requestAnimationFrame(updateNmScale);
  }

  function setupLayersAfterStyle() {
    if (!map) {
      return;
    }
    applyTacticalPalette();
    ensureSatellite();
    registerSilhouetteIcons();
    ensureBuildings();
    ensureBusinessLayers();
    ensureTerrain();
    reinjectCachedData();
    updateIconSizes();
    applyDisplaySymbols();
    if (typeof map.setPitch === "function") {
      map.setPitch(currentPitch);
    }
    styleRestorePending = false;
    var queued = Array.from(deferredUpdates.values());
    deferredUpdates.clear();
    queued.forEach(onHostMessage);
    scheduleNmScale();
  }

  /* Theme switch uses setStyle (GeoLibre vector). Custom layers restored on style.load. */
  function applyTheme(msg) {
    if (!map || !msg) {
      return;
    }
    var nextId = msg.id || currentThemeId;
    currentThemeId = nextId;
    if (msg.raster) {
      if (msg.raster.trailLineColor) {
        cache.trailColor = msg.raster.trailLineColor;
      }
      if (msg.raster.ownshipFillColor) {
        cache.ownshipFill = msg.raster.ownshipFillColor;
      }
    }
    var styleUrl = (msg.styleUrl && String(msg.styleUrl)) || resolveStyleUrl(currentThemeId);
    styleRestorePending = true;
    // DARK and TACTICAL share a URL. Never diff against mutated provider paint.
    map.setStyle(styleUrl, { diff: false });
    setDiag("THEME " + (msg.name || currentThemeId) + (currentThemeId === "satellite" ? " · IGN France" : " · GeoLibre"));
  }

  function applyProvider(msg) {
    if (!msg) {
      return;
    }
    currentProviderId = msg.id || currentProviderId;
    setDiag("PROVIDER " + (msg.name || currentProviderId));
  }

  function buildTrafficLabel(props) {
    var lines = [];
    var identity = props.gamertag || props.callsign || null;
    if (identity) {
      lines.push(String(identity));
    }
    var typeBits = [];
    if (props.aircraftType) {
      typeBits.push(String(props.aircraftType));
    } else if (props.aircraftModel) {
      typeBits.push(String(props.aircraftModel));
    } else if (props.tag) {
      typeBits.push(String(props.tag));
    }
    if (props.altitude != null && props.altitude !== "" && !isNaN(Number(props.altitude))) {
      typeBits.push(Math.round(Number(props.altitude)).toLocaleString("en-US") + " FT");
    }
    if (typeBits.length) {
      lines.push(typeBits.join(" · "));
    }
    if (props.speed != null && props.speed !== "" && !isNaN(Number(props.speed))) {
      lines.push("GS " + Math.round(Number(props.speed)) + " KT");
    }
    if (!lines.length && props.id) {
      lines.push(String(props.id));
    }
    return lines.join("\n");
  }

  function toGeoJsonFeatures(msgFeatures) {
    var features = [];
    if (!msgFeatures) {
      return features;
    }
    for (var i = 0; i < msgFeatures.length; i++) {
      var f = msgFeatures[i];
      if (!f || !f.coordinates || f.coordinates.length === 0) {
        continue;
      }
      var props = f.properties ? Object.assign({}, f.properties) : {};
      props.id = f.id;
      var geometryType = f.geometryType || (f.coordinates.length >= 2 ? "LineString" : "Point");
      var coordinates;
      if (geometryType === "Point") {
        coordinates = f.coordinates[0];
      } else if (geometryType === "Polygon") {
        coordinates = [f.coordinates];
      } else {
        coordinates = f.coordinates;
      }
      features.push({
        type: "Feature",
        properties: props,
        geometry: { type: geometryType, coordinates: coordinates }
      });
    }
    return features;
  }

  function applyTrafficCollection(collection, visible) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var pitch = typeof map.getPitch === "function" ? map.getPitch() : currentPitch;
    var zoom = map.getZoom();
    var elevatedFeatures = [];
    var groundFeatures = [];
    var stemFeatures = [];
    var srcFeatures = collection && collection.features ? collection.features : [];
    for (var i = 0; i < srcFeatures.length; i++) {
      var f = srcFeatures[i];
      if (!f || !f.geometry || f.geometry.type !== "Point") {
        continue;
      }
      var props = Object.assign({}, f.properties || {});
      props.label = buildTrafficLabel(props);
      // The C# bridge carries string properties. MapLibre rotation expects a number.
      if (props.heading != null && String(props.heading).trim() !== "" && Number.isFinite(Number(props.heading)))
        props.heading = Number(props.heading);
      else delete props.heading;
      props.aircraftIcon = aircraftIcon({type:props.aircraftType,model:props.aircraftModel,
        title:props.aircraftTitle},true,ICON_TRAFFIC);
      var lon = f.geometry.coordinates[0];
      var lat = f.geometry.coordinates[1];
      var alt = props.altitude != null && props.altitude !== "" ? Number(props.altitude) : 0;
      groundFeatures.push({
        type: "Feature",
        properties: props,
        geometry: { type: "Point", coordinates: [lon, lat] }
      });
      var elev = elevatedLngLat(lon, lat, alt, pitch, zoom);
      elevatedFeatures.push({
        type: "Feature",
        properties: props,
        geometry: { type: "Point", coordinates: elev }
      });
      if (elev[0] !== lon || elev[1] !== lat) {
        stemFeatures.push({
          type: "Feature",
          properties: { id: props.id },
          geometry: { type: "LineString", coordinates: [[lon, lat], elev] }
        });
      }
    }
    if (trafficSample !== null || traceTraffic)
      trafficProjection = elevatedFeatures;
    var trafficSrc = map.getSource(TRAFFIC_SOURCE);
    var groundSrc = map.getSource(TRAFFIC_GROUND_SOURCE);
    var stemsSrc = map.getSource(TRAFFIC_STEMS_SOURCE);
    if (trafficSrc) {
      trafficSrc.setData({ type: "FeatureCollection", features: elevatedFeatures });
    }
    if (groundSrc) {
      groundSrc.setData({ type: "FeatureCollection", features: groundFeatures });
    }
    if (stemsSrc) {
      stemsSrc.setData({ type: "FeatureCollection", features: stemFeatures });
    }
    var showGuides = pitch >= ALTITUDE_MIN_PITCH_DEG;
    setLayerVisibility(TRAFFIC_SYMBOL_LAYER, visible);
    setLayerVisibility(TRAFFIC_LABEL_LAYER, visible);
    setLayerVisibility(TRAFFIC_GROUND_LAYER, visible && showGuides);
    setLayerVisibility(TRAFFIC_STEMS_LAYER, visible && showGuides);
  }

  // Render only: called by camera event refreshes and style restoration.
  function applyOwnshipInternal(msg) {
    if (!map || !msg) {
      return;
    }
    ensureBusinessLayers();
    if (!msg.available) {
      var empty = emptyCollection();
      var os = map.getSource(OWNSHIP_SOURCE);
      var og = map.getSource(OWNSHIP_GROUND_SOURCE);
      var ost = map.getSource(OWNSHIP_STEMS_SOURCE);
      if (os) {
        os.setData(empty);
      }
      if (og) {
        og.setData(empty);
      }
      if (ost) {
        ost.setData(empty);
      }
      setDiag(msg.status || "POSITION UNAVAILABLE");
      return;
    }
    var lon = msg.lon;
    var lat = msg.lat;
    var heading = typeof msg.heading === "number" ? msg.heading : 0;
    var silhouette = msg.silhouette === "helicopter" ? "helicopter" : "airplane";
    var alt = typeof msg.altitude === "number" ? msg.altitude : 0;
    var pitch = typeof map.getPitch === "function" ? map.getPitch() : currentPitch;
    var zoom = map.getZoom();
    var elev = elevatedLngLat(lon, lat, alt, pitch, zoom);
    var props = { heading: heading, silhouette: silhouette, altitude: alt,
      aircraftIcon: aircraftIcon({title:msg.aircraftTitle,kind:silhouette},false,silhouette === "helicopter" ? ICON_HELICOPTER : ICON_AIRPLANE) };
    var ownSrc = map.getSource(OWNSHIP_SOURCE);
    var groundSrc = map.getSource(OWNSHIP_GROUND_SOURCE);
    var stemsSrc = map.getSource(OWNSHIP_STEMS_SOURCE);
    if (ownSrc) {
      ownSrc.setData({
        type: "FeatureCollection",
        features: [{ type: "Feature", properties: props, geometry: { type: "Point", coordinates: elev } }]
      });
    }
    if (groundSrc) {
      groundSrc.setData({
        type: "FeatureCollection",
        features: [{ type: "Feature", properties: props, geometry: { type: "Point", coordinates: [lon, lat] } }]
      });
    }
    if (stemsSrc) {
      var stems = emptyCollection();
      if (elev[0] !== lon || elev[1] !== lat) {
        stems.features.push({
          type: "Feature",
          properties: {},
          geometry: { type: "LineString", coordinates: [[lon, lat], elev] }
        });
      }
      stemsSrc.setData(stems);
    }
    var showGuides = pitch >= ALTITUDE_MIN_PITCH_DEG;
    setLayerVisibility(OWNSHIP_GROUND_LAYER, showGuides);
    setLayerVisibility(OWNSHIP_STEMS_LAYER, showGuides);
    setDiag((msg.status || "OWN") + " " + lat.toFixed(5) + ", " + lon.toFixed(5));
  }

  // Only host camera commands may move the camera; rendering must never emit move/pitch again.
  function applyOwnshipCamera(msg) {
    if (!map || !msg) {
      return;
    }
    follow = msg.follow !== false;
    if (!msg.available && follow) {
      return;
    }
    if (typeof msg.pitch === "number") {
      currentPitch = Math.max(PITCH_MIN, Math.min(PITCH_MAX, msg.pitch));
    }
    // The coordinator owns the camera in both modes. FREE center is independent of ownship.
    var camera = {pitch: currentPitch};
    if (Number.isFinite(msg.centerLon) && Number.isFinite(msg.centerLat))
      camera.center = [msg.centerLon, msg.centerLat];
    if (Number.isFinite(msg.zoom)) camera.zoom = msg.zoom;
    if (Number.isFinite(msg.bearing)) camera.bearing = msg.bearing;
    map.jumpTo(camera);
  }

  function applyOwnship(msg) {
    cache.ownship = msg;
    applyOwnshipCamera(msg);
    applyOwnshipInternal(msg);
  }

  function applyTrail(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(TRAIL_SOURCE);
    if (!source) {
      return;
    }
    var collection = emptyCollection();
    if (!(msg.clear || !msg.segments || msg.segments.length === 0)) {
      for (var i = 0; i < msg.segments.length; i++) {
        var seg = msg.segments[i];
        if (!seg.coordinates || seg.coordinates.length < 2) {
          if (seg.coordinates && seg.coordinates.length === 1) {
            collection.features.push({
              type: "Feature",
              properties: { id: seg.id },
              geometry: { type: "Point", coordinates: seg.coordinates[0] }
            });
          }
          continue;
        }
        collection.features.push({
          type: "Feature",
          properties: { id: seg.id },
          geometry: { type: "LineString", coordinates: seg.coordinates }
        });
      }
    }
    cache.trail = collection;
    cache.trailVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(TRAIL_LAYER, cache.trailVisible);
  }

  function applyFlightPlan(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(FLIGHTPLAN_SOURCE);
    if (!source) {
      return;
    }
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    cache.flightPlan = collection;
    cache.flightPlanVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(FLIGHTPLAN_LAYER, cache.flightPlanVisible);
  }

  function applyWaypoints(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(WAYPOINTS_SOURCE);
    if (!source) {
      return;
    }
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    cache.waypoints = collection;
    cache.waypointsVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(WAYPOINTS_CIRCLE_LAYER, cache.waypointsVisible);
    setLayerVisibility(WAYPOINTS_LABEL_LAYER, cache.waypointsVisible);
  }

  var trafficSample = null, trafficProjection = [], traceTraffic = false;
  function sampleTraffic(msg) {
    if (trafficSample !== null) clearTimeout(trafficSample);
    trafficSample = setTimeout(function () {
      trafficSample = null;
      if (!map || !cache.traffic) return;
      var features = trafficProjection, viewport = -1, symbols = -1, labels = -1;
      var pack = 0, generic = 0, fallback = 0;
      try {
        var canvas = map.getCanvas();
        viewport = features.filter(function(f) {
          var p = map.project(f.geometry.coordinates);
          return p.x>=0 && p.y>=0 && p.x<canvas.clientWidth && p.y<canvas.clientHeight;
        }).length;
        function rendered(layer) {
          if (!map.getLayer(layer)) return -1;
          return new Set(map.queryRenderedFeatures({layers:[layer]}).map(function(f){return f.properties.id;})).size;
        }
        symbols = rendered(TRAFFIC_SYMBOL_LAYER);
        labels = rendered(TRAFFIC_LABEL_LAYER);
      } catch (_) { /* style may still be loading */ }
      features.forEach(function(f) {
        var icon = f.properties.aircraftIcon || "";
        if (icon.indexOf("mfd-aircraft-pack-")===0) pack++;
        else if (icon.indexOf("mfd-aircraft-generic-")===0) generic++;
        else fallback++;
      });
      post("tfc:"+[msg.revision,map.getSource(TRAFFIC_SOURCE)?features.length:-1,
        viewport,symbols,labels,pack,generic,fallback,cache.trafficVisible?1:0].join(","));
    },250);
  }

  function applyTraffic(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    traceTraffic = msg.trace === true;
    cache.traffic = collection;
    cache.trafficVisible = msg.visible !== false;
    applyTrafficCollection(collection, cache.trafficVisible);
    if (msg.trace) sampleTraffic(msg);
  }

  function applyWeather(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(WEATHER_SOURCE);
    if (!source) {
      return;
    }
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    cache.weather = collection;
    cache.weatherVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(WEATHER_FILL_LAYER, cache.weatherVisible);
    setLayerVisibility(WEATHER_LINE_LAYER, cache.weatherVisible);
    setLayerVisibility(WEATHER_CIRCLE_LAYER, cache.weatherVisible);
  }

  function applyAirspaces(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(AIRSPACES_SOURCE);
    if (!source) {
      return;
    }
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    cache.airspaces = collection;
    cache.airspacesVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(AIRSPACES_FILL_LAYER, cache.airspacesVisible);
    setLayerVisibility(AIRSPACES_LINE_LAYER, cache.airspacesVisible);
  }

  function applyNavigation(msg) {
    if (!map) {
      return;
    }
    ensureBusinessLayers();
    var source = map.getSource(NAVIGATION_SOURCE);
    if (!source) {
      return;
    }
    var collection = msg.clear || !msg.features || msg.features.length === 0
      ? emptyCollection()
      : { type: "FeatureCollection", features: toGeoJsonFeatures(msg.features) };
    cache.navigation = collection;
    cache.navigationVisible = msg.visible !== false;
    source.setData(collection);
    setLayerVisibility(NAVIGATION_CIRCLE_LAYER, cache.navigationVisible);
    setLayerVisibility(NAVIGATION_LABEL_LAYER, cache.navigationVisible);
  }

  function applyRecenter(msg) {
    if (!map || typeof msg.lat !== "number" || typeof msg.lon !== "number") {
      return;
    }
    follow = true;
    map.jumpTo({
      center: [msg.lon, msg.lat],
      zoom: typeof msg.zoom === "number" ? msg.zoom : map.getZoom(),
      bearing: typeof msg.bearing === "number" ? msg.bearing : map.getBearing(),
      pitch: typeof msg.pitch === "number" ? msg.pitch : currentPitch
    });
  }

  function applyMode(msg) {
    follow = msg.follow !== false;
  }

  function applyStatus(msg) {
    if (msg && msg.label) {
      setDiag(msg.label);
    }
  }

  function applyTilt(msg) {
    if (!map) {
      return;
    }
    var delta = typeof msg.delta === "number" ? msg.delta : 0;
    var absolute = typeof msg.pitch === "number" ? msg.pitch : null;
    var next = absolute != null ? absolute : currentPitch + delta;
    next = Math.max(PITCH_MIN, Math.min(PITCH_MAX, next));
    if (Math.abs(next - currentPitch) < 0.01) {
      return;
    }
    currentPitch = next;
    map.easeTo({
      pitch: currentPitch,
      center: map.getCenter(),
      zoom: map.getZoom(),
      bearing: map.getBearing(),
      duration: 180
    });
    scheduleAltitudeProjection();
    setDiag("TILT " + Math.round(currentPitch) + "°");
  }

  function applyCamera(msg) {
    if (!map || !msg) {
      return;
    }
    if (typeof msg.pitch === "number") {
      currentPitch = Math.max(PITCH_MIN, Math.min(PITCH_MAX, msg.pitch));
    }
    var jump = {};
    if (typeof msg.lat === "number" && typeof msg.lon === "number") {
      jump.center = [msg.lon, msg.lat];
    }
    if (typeof msg.zoom === "number") {
      jump.zoom = msg.zoom;
    }
    if (typeof msg.bearing === "number") {
      jump.bearing = msg.bearing;
    }
    jump.pitch = currentPitch;
    map.jumpTo(jump);
  }

  function applyOverlayVisibility(msg) {
    if (!msg || !msg.overlays) {
      return;
    }
    ensureBusinessLayers();
    for (var i = 0; i < msg.overlays.length; i++) {
      var o = msg.overlays[i];
      var visible = o.visible !== false && o.enabled !== false;
      if (o.id === "overlay.trail") {
        cache.trailVisible = visible;
        setLayerVisibility(TRAIL_LAYER, visible);
      } else if (o.id === "overlay.flightplan") {
        cache.flightPlanVisible = visible;
        setLayerVisibility(FLIGHTPLAN_LAYER, visible);
      } else if (o.id === "overlay.waypoint") {
        cache.waypointsVisible = visible;
        setLayerVisibility(WAYPOINTS_CIRCLE_LAYER, visible);
        setLayerVisibility(WAYPOINTS_LABEL_LAYER, visible);
      } else if (o.id === "overlay.traffic") {
        cache.trafficVisible = visible;
        if (cache.traffic) {
          applyTrafficCollection(cache.traffic, visible);
        } else {
          setLayerVisibility(TRAFFIC_SYMBOL_LAYER, visible);
          setLayerVisibility(TRAFFIC_LABEL_LAYER, visible);
        }
      } else if (o.id === "overlay.weather") {
        cache.weatherVisible = visible;
        setLayerVisibility(WEATHER_FILL_LAYER, visible);
        setLayerVisibility(WEATHER_LINE_LAYER, visible);
        setLayerVisibility(WEATHER_CIRCLE_LAYER, visible);
      } else if (o.id === "overlay.airspace") {
        cache.airspacesVisible = visible;
        setLayerVisibility(AIRSPACES_FILL_LAYER, visible);
        setLayerVisibility(AIRSPACES_LINE_LAYER, visible);
      } else if (o.id === "overlay.navigation") {
        cache.navigationVisible = visible;
        setLayerVisibility(NAVIGATION_CIRCLE_LAYER, visible);
        setLayerVisibility(NAVIGATION_LABEL_LAYER, visible);
      }
    }
  }

  function applyOverlays(msg) {
    if (!msg || !msg.overlays) {
      return;
    }
    applyOverlayVisibility(msg);
  }

  function refreshAltitudeProjection() {
    if (cache.traffic) {
      applyTrafficCollection(cache.traffic, cache.trafficVisible !== false);
    }
    if (cache.ownship) {
      applyOwnshipInternal(cache.ownship);
    }
  }

  // Pitch, zoom and move can fire together during one camera update.
  function scheduleAltitudeProjection() {
    if (styleRestorePending) return;
    if (altitudeProjectionPending) {
      return;
    }
    altitudeProjectionPending = true;
    window.requestAnimationFrame(function () {
      altitudeProjectionPending = false;
      refreshAltitudeProjection();
    });
  }

  function onHostMessage(raw) {
    var msg = raw;
    if (typeof raw === "string") {
      try {
        msg = JSON.parse(raw);
      } catch (e) {
        return;
      }
    }
    if (!msg || !msg.type) {
      return;
    }
    // setStyle detaches the previous sources. Keep only the most recent snapshot
    // of each stream, in receipt order, until style.load restores the sources.
    if (styleRestorePending && msg.type !== "theme") {
      var key = msg.type + ":" + (msg.overlayId || msg.id || "");
      deferredUpdates.delete(key);
      deferredUpdates.set(key, msg);
      return;
    }
    if (msg.type === "aircraftIcons") {
      applyIconOptions(msg);
    } else if (msg.type === "displaySymbols") {
      applyDisplaySymbols(msg);
    } else if (msg.type === "theme") {
      applyTheme(msg);
    } else if (msg.type === "provider") {
      applyProvider(msg);
    } else if (msg.type === "ownship") {
      applyOwnship(msg);
    } else if (msg.type === "trail") {
      applyTrail(msg);
    } else if (msg.type === "updateFlightPlan") {
      applyFlightPlan(msg);
    } else if (msg.type === "updateWaypoints") {
      applyWaypoints(msg);
    } else if (msg.type === "updateTraffic") {
      applyTraffic(msg);
    } else if (msg.type === "updateWeather") {
      applyWeather(msg);
    } else if (msg.type === "updateAirspaces") {
      applyAirspaces(msg);
    } else if (msg.type === "updateNavigation") {
      applyNavigation(msg);
    } else if (msg.type === "overlayVisibility") {
      applyOverlayVisibility(msg);
    } else if (msg.type === "recenter") {
      applyRecenter(msg);
    } else if (msg.type === "mode") {
      applyMode(msg);
    } else if (msg.type === "status") {
      applyStatus(msg);
    } else if (msg.type === "overlays") {
      applyOverlays(msg);
    } else if (msg.type === "tilt") {
      applyTilt(msg);
    } else if (msg.type === "camera") {
      applyCamera(msg);
    }
  }

  // MapLibre 4.7.1 compact attribution starts expanded even with compact:true.
  // Close it once on startup using the native disclosure button; all credits
  // and links remain accessible, and user-opened attribution stays open.
  function collapseInitialAttribution() {
    var control = document.querySelector("#map .maplibregl-ctrl-attrib.maplibregl-compact.maplibregl-compact-show");
    var button = control && control.querySelector(".maplibregl-ctrl-attrib-button");
    if (button) button.click();
  }

  function scheduleResize() {
    if (!map) {
      return;
    }
    try {
      map.resize();
      scheduleNmScale();
    } catch (e) {
      /* ignore */
    }
  }

  try {
    if (typeof maplibregl === "undefined") {
      throw new Error("MapLibre library unavailable (network / CDN)");
    }

    if (typeof navigator !== "undefined" && navigator.onLine === false) {
      setDiag("No network — GeoLibre tiles unavailable");
    }

    var initialStyle = resolveStyleUrl(currentThemeId);
    if (!initialStyle) {
      throw new Error("Style invalid — GeoLibre style URL missing");
    }

    map = new maplibregl.Map({
      container: "map",
      style: initialStyle,
      center: [0, 0],
      zoom: 2,
      pitch: 0,
      maxPitch: PITCH_MAX,
      attributionControl: { compact: true },
      interactive: false
    });

    map.on("style.load", function () {
      setupLayersAfterStyle();
    });

    map.on("load", function () {
      scheduleResize();
      collapseInitialAttribution();
      var net = (typeof navigator !== "undefined" && navigator.onLine === false)
        ? " · OFFLINE"
        : "";
      setDiag("MapLibre ready · GeoLibre · " + currentThemeId + net);
      post({ type: "ready", source: "map-ready" });
      post("map-ready");
    });

    map.on("pitch", scheduleAltitudeProjection);
    map.on("zoom", scheduleAltitudeProjection);
    map.on("resize", scheduleNmScale);
    map.on("move", function () {
      scheduleNmScale();
      if ((typeof map.getPitch === "function" ? map.getPitch() : 0) >= ALTITUDE_MIN_PITCH_DEG) {
        scheduleAltitudeProjection();
      }
    });

    map.on("error", function (e) {
      var detail = (e && e.error && e.error.message) ? e.error.message : "unknown";
      setDiag(classifyMapError(detail));
      post({ type: "error", source: "map-error", message: detail });
      post("map-error:" + detail);
    });

    window.addEventListener("resize", scheduleResize);
    if (typeof ResizeObserver !== "undefined") {
      var ro = new ResizeObserver(scheduleResize);
      var el = document.getElementById("map");
      if (el) {
        ro.observe(el);
      }
    }

    if (typeof window.addEventListener === "function") {
      window.addEventListener("offline", function () {
        setDiag("No network — GeoLibre tiles unavailable");
      });
      window.addEventListener("online", function () {
        setDiag("Network restored · " + currentProviderId);
        scheduleResize();
      });
    }

    if (window.chrome && chrome.webview) {
      chrome.webview.addEventListener("message", function (ev) {
        onHostMessage(ev.data);
      });
    }
  } catch (err) {
    var initMsg = err && err.message ? err.message : String(err);
    setDiag("Init failed (JavaScript / MapLibre): " + initMsg);
    post({ type: "error", source: "map-error", message: initMsg });
    post("map-error");
  }
})();
