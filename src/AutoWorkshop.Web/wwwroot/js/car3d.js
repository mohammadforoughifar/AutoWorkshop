// ویرایشگر سه‌بعدی بدنه خودرو — Three.js (لوکال، بدون CDN)
// پروفایل‌های خودروهای موجود در کاتالوگ AutoWorkshop، شامل مدل‌های ایرانی و چینی.
// پروفایل بدنه جدا ساخته می‌شود تا هنگام پذیرش، شکل سه‌بعدی با مدل انتخابی کاربر عوض شود.
// جهت خودرو: جلو = +X ، سمت راست خودرو = +Z
const instances = new Map();

// kind: sedan | hatch | suv | pickup — ابعاد تقریبی به متر
const PROFILES = {
    'respect':      { kind: 'sedan',  L: 4.67, W: 1.84, bodyH: 0.52, cabinH: 0.46, wheel: 0.34 },
    'dignity':      { kind: 'suv',    L: 4.68, W: 1.90, bodyH: 0.74, cabinH: 0.58, wheel: 0.42 },
    'l90':          { kind: 'sedan',  L: 4.28, W: 1.74, bodyH: 0.55, cabinH: 0.53, wheel: 0.33 },
    'haval-h6':     { kind: 'suv',    L: 4.70, W: 1.89, bodyH: 0.72, cabinH: 0.59, wheel: 0.40 },
    'chery-tiggo-8-pro': { kind: 'suv', L: 4.72, W: 1.86, bodyH: 0.73, cabinH: 0.60, wheel: 0.40 },
    'chery-tiggo-7-pro': { kind: 'suv', L: 4.50, W: 1.84, bodyH: 0.70, cabinH: 0.57, wheel: 0.39 },
    'byd-song-plus': { kind: 'suv', L: 4.78, W: 1.89, bodyH: 0.73, cabinH: 0.60, wheel: 0.40 },
    'geely-coolray': { kind: 'suv', L: 4.33, W: 1.80, bodyH: 0.70, cabinH: 0.57, wheel: 0.38 },
    'peugeot-405':  { kind: 'sedan',  L: 4.41, W: 1.72, bodyH: 0.55, cabinH: 0.52, wheel: 0.33 },
    'peugeot-405-glx': { kind: 'sedan', L: 4.41, W: 1.72, bodyH: 0.55, cabinH: 0.52, wheel: 0.33 },
    'peugeot-pars': { kind: 'sedan', L: 4.49, W: 1.70, bodyH: 0.55, cabinH: 0.52, wheel: 0.33 },
    'peugeot-206':  { kind: 'hatch',  L: 3.84, W: 1.67, bodyH: 0.54, cabinH: 0.50, wheel: 0.32 },
    'peugeot-207':  { kind: 'hatch',  L: 3.90, W: 1.68, bodyH: 0.54, cabinH: 0.50, wheel: 0.32 },
    'samand':       { kind: 'sedan',  L: 4.50, W: 1.77, bodyH: 0.56, cabinH: 0.52, wheel: 0.34 },
    'dena':         { kind: 'sedan',  L: 4.56, W: 1.79, bodyH: 0.54, cabinH: 0.49, wheel: 0.34 },
    'tiba':         { kind: 'sedan',  L: 4.10, W: 1.64, bodyH: 0.53, cabinH: 0.51, wheel: 0.31 },
    'tara':         { kind: 'sedan',  L: 4.52, W: 1.77, bodyH: 0.55, cabinH: 0.50, wheel: 0.34 },
    'pride':        { kind: 'sedan',  L: 3.95, W: 1.62, bodyH: 0.56, cabinH: 0.55, wheel: 0.30 },
    'pride-131':    { kind: 'sedan',  L: 3.93, W: 1.61, bodyH: 0.56, cabinH: 0.55, wheel: 0.30 },
    'shahin':       { kind: 'sedan',  L: 4.45, W: 1.77, bodyH: 0.55, cabinH: 0.51, wheel: 0.34 },
    'pride-pickup': { kind: 'pickup', L: 4.10, W: 1.62, bodyH: 0.58, cabinH: 0.56, wheel: 0.31 },
    'default':      { kind: 'sedan',  L: 4.30, W: 1.76, bodyH: 0.54, cabinH: 0.50, wheel: 0.33 }
};

function silhouette(THREE, kind, L, Ht) {
    // سیلوئت جانبی واقعی خودرو (جلو = +X) — با منحنی‌های نرم به‌جای مکعب‌های کارتونی
    const s = new THREE.Shape();
    const y0 = 0.24;
    s.moveTo(-L / 2, y0 + 0.05);
    if (kind === 'pickup') {
        s.lineTo(-L / 2, Ht * 0.52);
        s.lineTo(-L * 0.02, Ht * 0.52);                    // کف/لبه اتاق بار تا پشت کابین
        s.quadraticCurveTo(L * 0.02, Ht * 0.54, L * 0.03, Ht * 0.72);
        s.lineTo(L * 0.05, Ht * 0.97);                    // ستون عقب کابین
        s.quadraticCurveTo(L * 0.06, Ht, L * 0.12, Ht);   // سقف کابین
        s.lineTo(L * 0.20, Ht * 0.99);
        s.quadraticCurveTo(L * 0.30, Ht * 0.82, L * 0.36, Ht * 0.64); // شیشه جلو و کاپوت
        s.quadraticCurveTo(L * 0.46, Ht * 0.58, L / 2, Ht * 0.46);
    } else if (kind === 'suv') {
        s.lineTo(-L / 2, Ht * 0.86);
        s.quadraticCurveTo(-L / 2, Ht * 0.94, -L * 0.40, Ht * 0.95);
        s.lineTo(L * 0.14, Ht);                            // سقف بلند و صاف
        s.quadraticCurveTo(L * 0.26, Ht * 0.98, L * 0.33, Ht * 0.72);
        s.quadraticCurveTo(L * 0.38, Ht * 0.60, L * 0.46, Ht * 0.57);
        s.quadraticCurveTo(L / 2, Ht * 0.54, L / 2, Ht * 0.40);
    } else if (kind === 'hatch') {
        s.lineTo(-L / 2, Ht * 0.60);
        s.quadraticCurveTo(-L * 0.46, Ht * 0.78, -L * 0.28, Ht * 0.93); // شیب تند هاچ تا سقف
        s.quadraticCurveTo(-L * 0.18, Ht, -L * 0.02, Ht);
        s.lineTo(L * 0.10, Ht);
        s.quadraticCurveTo(L * 0.22, Ht * 0.97, L * 0.30, Ht * 0.74);
        s.quadraticCurveTo(L * 0.36, Ht * 0.60, L * 0.45, Ht * 0.57);
        s.quadraticCurveTo(L / 2, Ht * 0.53, L / 2, Ht * 0.38);
    } else { // sedan
        s.lineTo(-L / 2, Ht * 0.58);
        s.quadraticCurveTo(-L / 2, Ht * 0.67, -L * 0.40, Ht * 0.67);   // لبه صندوق
        s.quadraticCurveTo(-L * 0.31, Ht * 0.69, -L * 0.24, Ht * 0.84); // شیشه عقب
        s.quadraticCurveTo(-L * 0.17, Ht * 0.99, -L * 0.03, Ht);        // سقف
        s.lineTo(L * 0.11, Ht);
        s.quadraticCurveTo(L * 0.23, Ht * 0.97, L * 0.31, Ht * 0.74);   // شیشه جلو
        s.quadraticCurveTo(L * 0.37, Ht * 0.61, L * 0.45, Ht * 0.59);   // کاپوت
        s.quadraticCurveTo(L / 2, Ht * 0.56, L / 2, Ht * 0.40);
    }
    s.quadraticCurveTo(L / 2, Ht * 0.28, L * 0.45, y0);
    s.lineTo(-L / 2, y0 + 0.05);
    return s;
}

function glassShape(THREE, kind, L, Ht) {
    const g = new THREE.Shape();
    if (kind === 'pickup') {
        g.moveTo(L * 0.07, Ht * 0.66); g.lineTo(L * 0.09, Ht * 0.94); g.lineTo(L * 0.19, Ht * 0.94);
        g.quadraticCurveTo(L * 0.27, Ht * 0.84, L * 0.32, Ht * 0.68); g.closePath();
    } else if (kind === 'suv') {
        g.moveTo(-L * 0.38, Ht * 0.70); g.lineTo(-L * 0.36, Ht * 0.90); g.lineTo(L * 0.13, Ht * 0.94);
        g.quadraticCurveTo(L * 0.24, Ht * 0.90, L * 0.30, Ht * 0.72); g.closePath();
    } else if (kind === 'hatch') {
        g.moveTo(-L * 0.26, Ht * 0.70); g.quadraticCurveTo(-L * 0.22, Ht * 0.90, -L * 0.05, Ht * 0.94);
        g.lineTo(L * 0.09, Ht * 0.94); g.quadraticCurveTo(L * 0.20, Ht * 0.88, L * 0.26, Ht * 0.72); g.closePath();
    } else {
        g.moveTo(-L * 0.22, Ht * 0.71); g.quadraticCurveTo(-L * 0.16, Ht * 0.94, -L * 0.03, Ht * 0.95);
        g.lineTo(L * 0.10, Ht * 0.95); g.quadraticCurveTo(L * 0.20, Ht * 0.90, L * 0.27, Ht * 0.72); g.closePath();
    }
    return g;
}

function extrudeCentered(THREE, shape, width, bevel = 0.055) {
    const depth = Math.max(0.4, width - bevel * 2);
    const geo = new THREE.ExtrudeGeometry(shape, {
        depth, steps: 1, bevelEnabled: true, bevelThickness: bevel, bevelSize: bevel * 0.9, bevelSegments: 4, curveSegments: 24
    });
    geo.translate(0, 0, -depth / 2);
    return geo;
}

function buildCar(THREE, key, colorHex) {
    const p = PROFILES[key] || PROFILES['default'];
    const car = new THREE.Group();
    const baseColor = new THREE.Color(colorHex || '#2563eb');
    const paint = new THREE.MeshPhysicalMaterial({ color: baseColor, metalness: 0.25, roughness: 0.28, clearcoat: 0.9, clearcoatRoughness: 0.18 });
    const darkPaint = new THREE.MeshPhysicalMaterial({ color: baseColor.clone().multiplyScalar(0.75), metalness: 0.25, roughness: 0.34, clearcoat: 0.7 });
    const glass = new THREE.MeshPhysicalMaterial({ color: 0x10151f, metalness: 0.1, roughness: 0.06, clearcoat: 1 });
    const trim = new THREE.MeshStandardMaterial({ color: 0x14181f, roughness: 0.62, metalness: 0.25 });
    const chrome = new THREE.MeshStandardMaterial({ color: 0xd7dde6, roughness: 0.22, metalness: 0.95 });
    const hubMat = new THREE.MeshStandardMaterial({ color: 0xb9c1cc, roughness: 0.3, metalness: 0.9 });
    const add = (geo, mat, name, x, y, z) => {
        const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z); m.name = name;
        m.castShadow = true; m.receiveShadow = false; car.add(m); return m;
    };
    const L = p.L, W = p.W;
    const Ht = p.kind === 'suv' ? 1.74 : p.kind === 'pickup' ? 1.52 : p.kind === 'hatch' ? 1.40 : 1.46;

    // بدنه اصلی فرم‌دار + باند شیشه‌ای
    add(extrudeCentered(THREE, silhouette(THREE, p.kind, L, Ht), W), paint, 'بدنه اصلی', 0, 0, 0);
    add(extrudeCentered(THREE, glassShape(THREE, p.kind, L, Ht), W * 0.8, 0.035), glass, 'سقف و شیشه‌ها', 0, 0.01, 0);

    // سقف و کاپوت و صندوق (قطعه‌های قابل علامت‌زنی روی فرم واقعی)
    const roofLen = p.kind === 'pickup' ? L * 0.16 : L * 0.3;
    const roofX = p.kind === 'pickup' ? L * 0.13 : 0;
    add(new THREE.BoxGeometry(roofLen, 0.035, W * 0.62), darkPaint, 'سقف', roofX, Ht + 0.005, 0);
    add(new THREE.BoxGeometry(L * 0.17, 0.03, W * 0.72), darkPaint, 'کاپوت', L * 0.40, Ht * 0.615, 0);
    if (p.kind === 'sedan')
        add(new THREE.BoxGeometry(L * 0.17, 0.03, W * 0.72), darkPaint, 'صندوق عقب', -L * 0.42, Ht * 0.685, 0);
    if (p.kind === 'hatch' || p.kind === 'suv')
        add(new THREE.BoxGeometry(0.035, Ht * 0.34, W * 0.6), darkPaint, p.kind === 'suv' ? 'در عقب (هاچ‌بک)' : 'در صندوق (هاچ‌بک)', -L / 2 - 0.02, Ht * 0.68, 0);
    if (p.kind === 'suv') for (const s of [1, -1])
        add(new THREE.BoxGeometry(L * 0.34, 0.045, 0.07), trim, 'ریل سقف', -L * 0.02, Ht + 0.055, s * W * 0.30);

    // درها، گلگیرها، دستگیره و آینه روی دو طرف بدنه
    for (const s of [1, -1]) {
        const tag = s === 1 ? 'راست' : 'چپ';
        const z = s * (W / 2 + 0.012);
        add(new THREE.BoxGeometry(L * 0.185, Ht * 0.34, 0.025), darkPaint, `در جلو ${tag}`, L * 0.15, Ht * 0.44, z);
        if (p.kind !== 'pickup')
            add(new THREE.BoxGeometry(L * 0.175, Ht * 0.34, 0.025), darkPaint, `در عقب ${tag}`, -L * 0.085, Ht * 0.44, z);
        add(new THREE.BoxGeometry(L * 0.11, 0.028, 0.03), chrome, `دستگیره در جلو ${tag}`, L * 0.20, Ht * 0.585, z);
        if (p.kind !== 'pickup')
            add(new THREE.BoxGeometry(L * 0.11, 0.028, 0.03), chrome, `دستگیره در عقب ${tag}`, -L * 0.035, Ht * 0.585, z);
        add(new THREE.BoxGeometry(0.07, 0.11, 0.2), trim, `آینه ${tag}`, L * 0.265, Ht * 0.70, s * (W / 2 + 0.08));
        add(new THREE.BoxGeometry(L * 0.16, Ht * 0.24, 0.025), darkPaint, `گلگیر جلو ${tag}`, L * 0.345, Ht * 0.30, z);
        add(new THREE.BoxGeometry(L * 0.16, Ht * 0.24, 0.025), darkPaint, `گلگیر عقب ${tag}`, -L * 0.345, Ht * 0.30, z);
        add(new THREE.BoxGeometry(L * 0.5, 0.055, 0.03), trim, `رکاب ${tag}`, 0, 0.27, z);
    }

    // جلوپنجره، چراغ‌ها و سپرها
    add(new THREE.BoxGeometry(0.045, Ht * 0.11, W * 0.52), trim, 'جلوپنجره', L / 2 + 0.035, Ht * 0.47, 0);
    const frontLight = new THREE.MeshStandardMaterial({ color: 0xf8fafc, emissive: 0xfff2c4, emissiveIntensity: 0.55, roughness: 0.2, metalness: 0.4 });
    const rearLight = new THREE.MeshStandardMaterial({ color: 0x991b1b, emissive: 0xdc2626, emissiveIntensity: 0.45 });
    for (const s of [1, -1]) {
        add(new THREE.BoxGeometry(0.045, Ht * 0.065, W * 0.20), frontLight, 'چراغ جلو', L / 2 + 0.03, Ht * 0.52, s * W * 0.31);
        add(new THREE.BoxGeometry(0.045, Ht * 0.055, W * 0.19), rearLight, 'چراغ عقب', -L / 2 - 0.03, Ht * 0.55, s * W * 0.31);
    }
    add(new THREE.BoxGeometry(0.16, Ht * 0.15, W * 0.96), trim, 'سپر جلو', L / 2 + 0.01, Ht * 0.25, 0);
    add(new THREE.BoxGeometry(0.16, Ht * 0.15, W * 0.96), trim, 'سپر عقب', -L / 2 - 0.01, Ht * 0.25, 0);

    // وانت: کف و دیواره اتاق بار روی سیلوئت
    if (p.kind === 'pickup') {
        add(new THREE.BoxGeometry(L * 0.47, 0.045, W * 0.8), trim, 'کف اتاق بار', -L * 0.255, Ht * 0.535, 0);
        for (const s of [1, -1]) {
            const tag = s === 1 ? 'راست' : 'چپ';
            add(new THREE.BoxGeometry(L * 0.47, Ht * 0.17, 0.035), darkPaint, `دیواره اتاق بار ${tag}`, -L * 0.255, Ht * 0.60, s * (W / 2 - 0.035));
        }
        add(new THREE.BoxGeometry(0.04, Ht * 0.17, W * 0.8), darkPaint, 'در عقب اتاق بار', -L * 0.485, Ht * 0.60, 0);
    }

    // چرخ‌ها: تایر + رینگ + پره
    const tireGeo = new THREE.CylinderGeometry(p.wheel, p.wheel, W * 0.115, 36);
    const rimGeo = new THREE.CylinderGeometry(p.wheel * 0.60, p.wheel * 0.60, W * 0.12, 24);
    for (const x of [L * 0.335, -L * 0.335]) for (const s of [1, -1]) {
        const z = s * (W / 2 - 0.015);
        const tire = add(tireGeo, trim, 'چرخ', x, p.wheel, z); tire.rotation.x = Math.PI / 2;
        const rim = add(rimGeo, hubMat, 'رینگ', x, p.wheel, z); rim.rotation.x = Math.PI / 2;
        for (let i = 0; i < 5; i++) {
            const spoke = add(new THREE.BoxGeometry(p.wheel * 0.15, p.wheel * 0.86, 0.018), hubMat, 'رینگ',
                x, p.wheel, z + s * W * 0.062);
            spoke.rotation.z = (i / 5) * Math.PI;
        }
    }
    return { group: car, paints: [paint, darkPaint] };
}

const REAL_MODEL_ASSETS = {
    'haval-h6': { url: '/models/cars/haval-h6.glb', title: 'GWM Haval H6 HEV 2024' },
    samand: { url: '/models/cars/samand-x7.glb', title: 'Samand X7' },
    'peugeot-206': { url: '/models/cars/peugeot-206.glb', title: 'Peugeot 206' }
};

// بارگذاری مدل واقعی فقط زمانی انجام می‌شود که کاربر صریحاً آن را انتخاب کند.
// فایل GLB اصلی تغییر داده نمی‌شود؛ چرخش/مقیاس/مرکز‌بندی صرفاً برای نمایش است.
async function loadGlbModel(THREE, GLTFLoader, url, modelKey) {
    const loader = new GLTFLoader();
    // همه مدل‌ها با KHR_draco_mesh_compression فشرده شده‌اند؛ بنابراین decoder
    // دریکو برای هر سه مدل لازم است (برای مدل‌های بدون دریکو، بارگذاری بی‌اثر است).
    {
        const { DRACOLoader } = await import('/lib/three/addons/loaders/DRACOLoader.js');
        const draco = new DRACOLoader();
        draco.setDecoderPath('/lib/three/draco/');
        loader.setDRACOLoader(draco);
    }
    const gltf = await loader.loadAsync(url);
    const model = gltf.scene;

    // این export از Blender طول خودرو را روی Z دارد. آن را روی X می‌چرخانیم
    // تا دکمه‌های جلو/عقب viewer با قرارداد existing (جلو = +X) هماهنگ باشند.
    model.rotation.y = Math.PI / 2;
    model.updateMatrixWorld(true);

    const box = new THREE.Box3().setFromObject(model);
    const size = box.getSize(new THREE.Vector3());
    const scale = 4.45 / Math.max(size.x, size.z, 0.001);
    model.scale.setScalar(scale);
    model.updateMatrixWorld(true);

    const box2 = new THREE.Box3().setFromObject(model);
    model.position.x -= (box2.min.x + box2.max.x) / 2;
    model.position.z -= (box2.min.z + box2.max.z) / 2;
    model.position.y -= box2.min.y;
    model.updateMatrixWorld(true);

    model.traverse(o => {
        if (o.isMesh) {
            o.castShadow = true;
            o.receiveShadow = true;
            if (!o.name) o.name = `${REAL_MODEL_ASSETS[modelKey]?.title || 'خودرو'} — مدل واقعی`;
        }
    });
    const wrap = new THREE.Group();
    wrap.name = REAL_MODEL_ASSETS[modelKey]?.title || 'Real car model';
    wrap.add(model);
    return { group: wrap, paints: [] };
}

function showProcedural(inst, carKey, colorHex) {
    if (inst.car) inst.scene.remove(inst.car);
    const built = buildCar(inst.THREE, carKey, colorHex);
    inst.car = built.group;
    inst.paints = built.paints;
    inst.carKey = carKey;
    inst.colorHex = colorHex;
    inst.source = 'procedural';
    inst.scene.add(inst.car);
    inst.markerGroup.visible = true;
}

export async function initCar3D(canvasId, dotNetRef, readOnly, carKey, colorHex) {
    // Three.js به‌صورت لوکال داخل wwwroot/lib/three قرار دارد (بدون نیاز به اینترنت/CDN)
    const THREE = await import('/lib/three/three.module.js');
    const { OrbitControls } = await import('/lib/three/addons/controls/OrbitControls.js');
    const { GLTFLoader } = await import('/lib/three/addons/loaders/GLTFLoader.js');
    const { RoomEnvironment } = await import('/lib/three/addons/environments/RoomEnvironment.js');

    const canvas = document.getElementById(canvasId);
    if (!canvas) return;
    const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.05;
    const scene = new THREE.Scene();
    const pmrem = new THREE.PMREMGenerator(renderer);
    scene.environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture; // بازتاب واقعی نور روی رنگ بدنه
    const camera = new THREE.PerspectiveCamera(42, 1, 0.1, 100);
    camera.position.set(5.2, 3.2, 5.2);

    const controls = new OrbitControls(camera, canvas);
    controls.enableDamping = true; controls.dampingFactor = 0.08;
    controls.minDistance = 3.2; controls.maxDistance = 11;
    controls.maxPolarAngle = Math.PI * 0.52; controls.target.set(0, 0.55, 0);
    controls.autoRotate = true; controls.autoRotateSpeed = 0.7;
    canvas.addEventListener('pointerdown', () => controls.autoRotate = false, { once: true });

    scene.add(new THREE.HemisphereLight(0xffffff, 0x334155, 1.15));
    const key = new THREE.DirectionalLight(0xffffff, 2.2); key.position.set(4, 7, 3);
    key.castShadow = true; key.shadow.mapSize.set(2048, 2048);
    key.shadow.camera.left = -5; key.shadow.camera.right = 5; key.shadow.camera.top = 5; key.shadow.camera.bottom = -5;
    scene.add(key);
    const fill = new THREE.DirectionalLight(0x99ccff, 0.8); fill.position.set(-5, 3, -4); scene.add(fill);

    const ground = new THREE.Mesh(new THREE.CircleGeometry(3.6, 48),
        new THREE.MeshStandardMaterial({ color: 0xe2e8f0, roughness: 1 }));
    ground.rotation.x = -Math.PI / 2; ground.name = '__ground'; ground.receiveShadow = true; scene.add(ground);
    const shadowCatcher = new THREE.Mesh(new THREE.CircleGeometry(3.6, 48), new THREE.ShadowMaterial({ opacity: 0.22 }));
    shadowCatcher.rotation.x = -Math.PI / 2; shadowCatcher.position.y = 0.001; shadowCatcher.receiveShadow = true; scene.add(shadowCatcher);

    const markerGroup = new THREE.Group(); scene.add(markerGroup);
    const initial = buildCar(THREE, carKey, colorHex);
    scene.add(initial.group);
    const inst = {
        THREE, renderer, scene, camera, controls, markerGroup, dotNetRef, readOnly, raf: 0,
        car: initial.group, paints: initial.paints, carKey, colorHex,
        source: 'procedural', sourceRequest: 0, real: null,
        realModels: new Map(), realPromises: new Map(), loader: GLTFLoader
    };
    instances.set(canvasId, inst);

    // تعویض مدل بدنه همیشه به نمای procedural برمی‌گردد؛ مدل واقعی گزینه‌ای جدا است.
    inst.rebuild = (newKey, newColor) => {
        inst.sourceRequest++;
        showProcedural(inst, newKey, newColor);
    };

    const resize = () => {
        const w = canvas.clientWidth || canvas.parentElement.clientWidth || 640;
        const h = canvas.clientHeight || 380;
        renderer.setSize(w, h, false); camera.aspect = w / h; camera.updateProjectionMatrix();
    };
    resize(); window.addEventListener('resize', resize); inst.resize = resize;

    let downX = 0, downY = 0;
    canvas.addEventListener('pointerdown', e => { downX = e.clientX; downY = e.clientY; });
    canvas.addEventListener('pointerup', e => {
        if (readOnly || !['procedural', 'real'].includes(inst.source)
            || Math.hypot(e.clientX - downX, e.clientY - downY) > 6) return;
        // هنگام دانلود GLB، مدل procedural هنوز روی صحنه است؛ کلیک را نادیده می‌گیریم تا مختصات اشتباه ثبت نشود.
        if (inst.source === 'real' && (!inst.real || inst.car !== inst.real.group)) return;
        const rect = canvas.getBoundingClientRect();
        const mouse = new THREE.Vector2(((e.clientX - rect.left) / rect.width) * 2 - 1,
            -((e.clientY - rect.top) / rect.height) * 2 + 1);
        const ray = new THREE.Raycaster(); ray.setFromCamera(mouse, camera);
        const hits = ray.intersectObjects(inst.car.children, inst.source === 'real');
        if (!hits.length) return;
        const hit = hits[0];
        const n = hit.face.normal.clone().transformDirection(hit.object.matrixWorld);
        const view = Math.abs(n.y) > 0.6 ? 'بالا' : Math.abs(n.z) >= Math.abs(n.x)
            ? (n.z > 0 ? 'راست' : 'چپ') : (n.x > 0 ? 'جلو' : 'عقب');
        dotNetRef.invokeMethodAsync('OnPointPicked', JSON.stringify({
            x: hit.point.x, y: hit.point.y, z: hit.point.z,
            normalX: n.x, normalY: n.y, normalZ: n.z,
            bodyPart: hit.object.name || (inst.source === 'real' ? 'بدنهٔ سمند X7' : 'بدنه'), viewName: view
        }));
    });

    const loop = () => { inst.raf = requestAnimationFrame(loop); controls.update(); renderer.render(scene, camera); };
    loop();
}

export function resizeCar3D(canvasId) {
    const inst = instances.get(canvasId); if (!inst) return;
    inst.resize?.();
}
export function setCarModel(canvasId, carKey, colorHex) {
    const inst = instances.get(canvasId); if (!inst) return;
    // ممکن است OnAfterRender و انتخاب منبع تقریباً هم‌زمان رخ دهند؛ بازسازی تکراری
    // همان مدل، نمای واقعی در حال بارگذاری را به procedural برنمی‌گرداند.
    if (carKey === inst.carKey) {
        if (colorHex !== inst.colorHex) setPaintColor(canvasId, colorHex);
        return;
    }
    inst.rebuild(carKey, colorHex);
}
export function setPaintColor(canvasId, colorHex) {
    const inst = instances.get(canvasId); if (!inst || !colorHex) return;
    inst.colorHex = colorHex;
    if (inst.source !== 'procedural') return;
    const THREE = inst.THREE;
    inst.paints?.forEach((mat, i) => mat.color.set(new THREE.Color(colorHex).multiplyScalar(i === 0 ? 1 : 0.78)));
}

// هر دو منبع امکان ثبت آسیب دارند؛ GLB واقعی برای سمند، پژو ۲۰۶ و Haval H6 در دسترس است.
export async function setCarSource(canvasId, source, carKey) {
    const inst = instances.get(canvasId); if (!inst) return;
    // کلید مدل را از Blazor می‌گیریم تا انتخاب سریع مدل/منبع race condition نداشته باشد.
    if (carKey && carKey !== inst.carKey) inst.rebuild(carKey, inst.colorHex);
    if (source !== 'procedural' && source !== 'real') throw new Error('منبع نمای سه‌بعدی نامعتبر است.');

    const request = ++inst.sourceRequest;
    if (source === 'procedural') {
        if (inst.source !== 'procedural') showProcedural(inst, inst.carKey, inst.colorHex);
        else { inst.source = 'procedural'; inst.markerGroup.visible = true; }
        return;
    }

    const modelKey = inst.carKey;
    const asset = REAL_MODEL_ASSETS[modelKey];
    if (!asset) throw new Error('برای این خودرو مدل واقعی در دسترس نیست.');

    // کلیک هنگام دانلود نادیده گرفته می‌شود؛ بعد از آماده‌شدن، نقاط روی GLB واقعی نمایش داده می‌شوند.
    inst.source = 'real';
    inst.markerGroup.visible = false;
    try {
        let real = inst.realModels.get(modelKey);
        if (!real) {
            let promise = inst.realPromises.get(modelKey);
            if (!promise) {
                promise = loadGlbModel(inst.THREE, inst.loader, asset.url, modelKey)
                    .then(loaded => { inst.realModels.set(modelKey, loaded); return loaded; });
                inst.realPromises.set(modelKey, promise);
            }
            try { real = await promise; }
            finally {
                if (inst.realPromises.get(modelKey) === promise) inst.realPromises.delete(modelKey);
            }
        }
        // اگر کاربر حین دانلود خودرو یا منبع دیگری را انتخاب کند، مدل دیررس اعمال نمی‌شود.
        if (request !== inst.sourceRequest || !real) return;
        if (inst.car !== real.group) {
            inst.scene.remove(inst.car);
            inst.car = real.group;
            inst.paints = [];
            inst.scene.add(inst.car);
        }
        inst.real = real;
        inst.source = 'real';
        inst.markerGroup.visible = true;
    } catch (error) {
        if (request === inst.sourceRequest) showProcedural(inst, inst.carKey, inst.colorHex);
        throw error;
    }
}

export function setMarkers(canvasId, markers) {
    const inst = instances.get(canvasId); if (!inst) return;
    const { THREE, markerGroup } = inst;
    while (markerGroup.children.length) markerGroup.remove(markerGroup.children[0]);
    const colors = [0xf59e0b, 0xf97316, 0xef4444, 0x7c3aed];
    markers.forEach((m, i) => {
        const color = colors[Math.min(m.severity ?? 1, 3)];
        const s = new THREE.Mesh(new THREE.SphereGeometry(0.075, 20, 20),
            new THREE.MeshStandardMaterial({ color, emissive: color, emissiveIntensity: 0.55 }));
        s.position.set(m.x, m.y, m.z); markerGroup.add(s);
        const ring = new THREE.Mesh(new THREE.SphereGeometry(0.115, 20, 20),
            new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.25 }));
        ring.position.copy(s.position); markerGroup.add(ring);
        const cv = document.createElement('canvas'); cv.width = cv.height = 96;
        const ctx = cv.getContext('2d');
        ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(48, 48, 40, 0, 7); ctx.fill();
        ctx.fillStyle = '#0f172a'; ctx.font = 'bold 52px sans-serif';
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(String(i + 1), 48, 50);
        const tex = new THREE.CanvasTexture(cv);
        const spr = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, depthTest: false }));
        spr.scale.set(0.22, 0.22, 1);
        spr.position.set(m.x, m.y + 0.16, m.z); markerGroup.add(spr);
    });
}

// نماهای آماده دوربین: جلو = +X ، سمت راست خودرو = +Z
const VIEWS = {
    iso:   [5.2, 3.1, 5.2],
    front: [6.8, 1.4, 0],
    rear:  [-6.8, 1.4, 0],
    right: [0, 1.5, 6.8],
    left:  [0, 1.5, -6.8],
    top:   [0.01, 8.6, 0.01]
};
export function setCarView(canvasId, view) {
    const inst = instances.get(canvasId); if (!inst) return;
    const pos = VIEWS[view] || VIEWS.iso;
    inst.controls.autoRotate = false;
    inst.camera.position.set(pos[0], pos[1], pos[2]);
    inst.controls.target.set(0, 0.55, 0);
    inst.controls.update();
}
export function setAutoRotate(canvasId, enabled) {
    const inst = instances.get(canvasId); if (!inst) return;
    inst.controls.autoRotate = !!enabled;
}
export function fitFullView(canvasId) { setCarView(canvasId, 'iso'); }
export function fullscreenCar3D(canvasId) {
    const canvas = document.getElementById(canvasId); if (!canvas) return;
    const wrap = canvas.closest('.car3d-wrap') || canvas;
    if (document.fullscreenElement) document.exitFullscreen();
    else wrap.requestFullscreen?.();
}

export function disposeCar3D(canvasId) {
    const inst = instances.get(canvasId); if (!inst) return;
    cancelAnimationFrame(inst.raf); window.removeEventListener('resize', inst.resize);
    inst.renderer.dispose(); instances.delete(canvasId);
}
