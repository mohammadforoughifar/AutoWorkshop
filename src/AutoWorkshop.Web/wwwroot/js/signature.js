window.quoteSignature = (() => {
  const canvases = new Map();
  function init(id) {
    const c = document.getElementById(id);
    if (!c || canvases.has(id)) return;
    const ctx = c.getContext('2d');
    const ratio = Math.max(window.devicePixelRatio || 1, 1);
    const rect = c.getBoundingClientRect();
    c.width = Math.max(1, Math.round(rect.width * ratio));
    c.height = Math.max(1, Math.round(rect.height * ratio));
    ctx.scale(ratio, ratio);
    ctx.lineWidth = 2.5; ctx.lineCap = 'round'; ctx.lineJoin = 'round'; ctx.strokeStyle = '#152b4a';
    let drawing = false, ink = false;
    const point = e => { const r = c.getBoundingClientRect(); return { x: e.clientX-r.left, y: e.clientY-r.top }; };
    c.addEventListener('pointerdown', e => { e.preventDefault(); drawing = true; c.setPointerCapture(e.pointerId); const p=point(e); ctx.beginPath(); ctx.moveTo(p.x,p.y); });
    c.addEventListener('pointermove', e => { if(!drawing) return; e.preventDefault(); const p=point(e); ctx.lineTo(p.x,p.y); ctx.stroke(); ink=true; });
    const end = e => { if(drawing){ drawing=false; try{c.releasePointerCapture(e.pointerId);}catch{} } };
    c.addEventListener('pointerup', end); c.addEventListener('pointercancel', end);
    canvases.set(id, { c, ctx, ink });
    c.dataset.signatureInk = '0';
    c.addEventListener('pointermove', () => { if(drawing) c.dataset.signatureInk = '1'; });
  }
  function clear(id) { const c=document.getElementById(id); if(!c) return; const ctx=c.getContext('2d'); ctx.clearRect(0,0,c.width,c.height); c.dataset.signatureInk='0'; }
  function toDataUrl(id) { const c=document.getElementById(id); return c && c.dataset.signatureInk==='1' ? c.toDataURL('image/png') : ''; }
  return { init, clear, toDataUrl };
})();
