"""Write a self-contained web viewer for the cushion: viewer.html with the export embedded.

  python3 art-source/blender/items/cushion/make_viewer.py [out.html]   (default: out/viewer.html)

The committed exports/item_cushion.gltf is embedded with its .bin as a base64 data URI, so the one
HTML file works on its own (three.js 0.160.0 and its GLTFLoader / OrbitControls load from
cdn.jsdelivr.net, pinned). It can be orbited and zoomed, and shows its declared 1.60 x 1.15 m
footprint (the dog bed's) as an outline on the ground. The viewer is for review only and is not committed (out/ is
git-ignored). A colour switcher lists the bed's ten colours from cushion_colours.json and tints the
fabric material live (its base colour, as the game will with glTF baseColorFactor). Needs no Blender.
"""
import base64
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
EXP = os.path.join(HERE, "exports")
OUT = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(HERE, "out", "viewer.html")
THREE = "https://cdn.jsdelivr.net/npm/three@0.160.0"

PAGE = """<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Cushion model viewer</title>
<style>
:root { --bg: #f1ece3; --ink: #28241f; --sub: #69625a; --panel: rgba(255,255,255,0.78); --line: #8a8178; }
@media (prefers-color-scheme: dark) {
  :root:not([data-theme="light"]) { --bg: #1f2124; --ink: #ece7de; --sub: #a59e94; --panel: rgba(30,32,36,0.8); --line: #8f8a82; }
}
:root[data-theme="dark"] { --bg: #1f2124; --ink: #ece7de; --sub: #a59e94; --panel: rgba(30,32,36,0.8); --line: #8f8a82; }
html, body { margin: 0; height: 100%%; background: var(--bg); color: var(--ink);
  font: 15px/1.4 system-ui, -apple-system, "Segoe UI", sans-serif; overflow: hidden; }
#view { position: fixed; inset: 0; }
#info { position: fixed; left: 16px; right: 16px; top: 12px; max-width: 540px; padding: 10px 14px;
  background: var(--panel); border-radius: 10px; }
#info h1 { font-size: 17px; margin: 0 0 2px; }
#info p { margin: 0; color: var(--sub); font-size: 13px; }
#controls { position: fixed; left: 16px; bottom: 16px; display: flex; gap: 8px; flex-wrap: wrap; }
button { font: inherit; font-size: 14px; padding: 8px 14px; border-radius: 8px; border: 1px solid var(--sub);
  background: var(--panel); color: var(--ink); }
#swatches { position: fixed; left: 16px; right: 16px; bottom: 112px; max-height: 30vh; overflow-y: auto;
  padding: 8px 10px; background: var(--panel); border-radius: 10px; }
#current { font-size: 13px; color: var(--sub); margin: 0 2px 6px; }
.grp { display: flex; flex-wrap: wrap; gap: 6px; }
.sw { display: inline-flex; align-items: center; gap: 6px; font-size: 13px; padding: 5px 9px; }
.sw[aria-pressed="true"] { outline: 2px solid var(--ink); }
.chip { width: 14px; height: 14px; border-radius: 3px; border: 1px solid var(--sub); display: inline-block; }
#view { top: 120px; bottom: calc(30vh + 120px); }
@media (min-width: 900px) {
  #swatches { left: auto; right: 16px; top: 12px; bottom: 16px; width: 340px; max-height: none; }
  #view { top: 0; bottom: 0; right: 372px; }
}
</style>
</head>
<body>
<div id="view"></div>
<div id="info"><h1>Cushion (#412): puffy tufted floor cushion</h1>
<p>%(tris)d triangles &middot; %(sx).2f &times; %(sy).2f &times; %(sz).2f m, rest top %(top).2f m &middot;
dashed line: its 1.60 &times; 1.15 m footprint (the dog bed's). Drag to orbit, pinch or scroll to zoom.</p></div>
<div id="swatches"><div id="current"></div><div class="grp" id="grp"></div></div>
<div id="controls"><button id="spin">Turntable: on</button><button id="slab">Footprint: on</button>
<button id="cam">Game camera</button></div>
<script type="importmap">
{ "imports": { "three": "%(three)s/build/three.module.js", "three/addons/": "%(three)s/examples/jsm/" } }
</script>
<script type="module">
import * as THREE from "three";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
const GLTF = %(gltf)s;
const css = (k) => getComputedStyle(document.documentElement).getPropertyValue(k).trim();
const el = document.getElementById("view");
const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
renderer.outputColorSpace = THREE.SRGBColorSpace;
el.appendChild(renderer.domElement);
const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(35, 1, 0.01, 50);
camera.position.set(-2.0, 1.8, 2.5);
const controls = new OrbitControls(camera, renderer.domElement);
controls.target.set(0, 0.12, 0);
controls.enableDamping = true;
controls.autoRotate = true;
controls.autoRotateSpeed = 1.2;
scene.add(new THREE.HemisphereLight(0xffffff, 0x8a7f70, 1.6));
const sun = new THREE.DirectionalLight(0xfff2dd, 2.2);
sun.position.set(-1.5, 2.5, 2);
scene.add(sun);
const ground = new THREE.Mesh(new THREE.CircleGeometry(1.35, 64),
  new THREE.MeshBasicMaterial({ color: 0x000000, transparent: true, opacity: 0.10 }));
ground.rotation.x = -Math.PI / 2; ground.position.y = -0.001; scene.add(ground);
const slabPts = [[-0.8, -0.575], [0.8, -0.575], [0.8, 0.575], [-0.8, 0.575], [-0.8, -0.575]]
  .map(([x, z]) => new THREE.Vector3(x, 0.002, z));
const slab = new THREE.Line(new THREE.BufferGeometry().setFromPoints(slabPts),
  new THREE.LineDashedMaterial({ color: new THREE.Color(css("--line")), dashSize: 0.05, gapSize: 0.035 }));
slab.computeLineDistances(); scene.add(slab);
const COLOURS = %(colours)s;
let fabric = null;
function paint(c) {
  if (fabric) fabric.color.set(c.fabric);
  document.getElementById("current").textContent = "Colour: " + c.name + " (" + c.fabric + ")" +
    (c.name === COLOURS.default ? ", the default" : "") + ". The game picks one at random.";
  document.querySelectorAll(".sw").forEach((b) => b.setAttribute("aria-pressed", b.dataset.name === c.name ? "true" : "false"));
}
for (const c of COLOURS.colours) {
  const b = document.createElement("button"); b.className = "sw"; b.dataset.name = c.name;
  b.innerHTML = '<span class="chip" style="background:' + c.fabric + '"></span>' + c.name;
  b.onclick = () => paint(c); document.getElementById("grp").appendChild(b);
}
new GLTFLoader().parse(JSON.stringify(GLTF), "", (g) => { scene.add(g.scene);
  g.scene.traverse((o) => { if (o.isMesh) for (const m of [].concat(o.material)) {
    if (m.name === COLOURS.tint_material) fabric = m; } });
  paint(COLOURS.colours.find((c) => c.name === COLOURS.default)); },
  (e) => { document.querySelector("#info p").textContent = "Could not load the model: " + e; });
function resize() {
  const w = el.clientWidth, h = el.clientHeight;
  renderer.setSize(w, h); camera.aspect = w / h;
  camera.fov = w < h ? 64 : 35; camera.updateProjectionMatrix();
}
window.addEventListener("resize", resize); resize();
renderer.setAnimationLoop(() => { controls.update(); renderer.render(scene, camera); });
document.getElementById("spin").onclick = (e) => {
  controls.autoRotate = !controls.autoRotate; e.target.textContent = "Turntable: " + (controls.autoRotate ? "on" : "off");
};
document.getElementById("slab").onclick = (e) => {
  slab.visible = !slab.visible; e.target.textContent = "Footprint: " + (slab.visible ? "on" : "off");
};
document.getElementById("cam").onclick = () => {
  // the game camera's direction: pitch 45, yaw -40 (from the front-left); glTF front is +Z
  const d = 3.0, p = Math.PI / 4, y = -40 * Math.PI / 180;
  controls.autoRotate = false; document.getElementById("spin").textContent = "Turntable: off";
  camera.position.set(Math.sin(y) * Math.cos(p) * d, 0.12 + Math.sin(p) * d, Math.cos(y) * Math.cos(p) * d);
  controls.target.set(0, 0.12, 0);
};
</script>
</body>
</html>
"""


def main():
    with open(os.path.join(EXP, "item_cushion.gltf")) as fh:
        j = json.load(fh)
    with open(os.path.join(EXP, j["buffers"][0]["uri"]), "rb") as fh:
        binb = fh.read()
    j["buffers"][0]["uri"] = "data:application/octet-stream;base64," + base64.b64encode(binb).decode()
    with open(os.path.join(EXP, "cushion_stats.json")) as fh:
        st = json.load(fh)
    with open(os.path.join(HERE, "cushion_colours.json")) as fh:
        cols = json.load(fh)
    sx, sy, sz = st["size_xyz_m"]
    html = PAGE % {"gltf": json.dumps(j, separators=(",", ":")), "three": THREE, "tris": st["tris"]["total"],
                   "colours": json.dumps({k: cols[k] for k in ("default", "tint_material", "colours")}),
                   "sx": sx, "sy": sy, "sz": sz, "top": st["rest_top_m"]}
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w") as fh:
        fh.write(html)
    print("wrote %s (%.0f KB)" % (OUT, os.path.getsize(OUT) / 1024))


if __name__ == "__main__":
    main()
