window.dibujarLamina = function (canvasId, anchoLamina, altoLamina, ubicaciones) {
    function norm(n) { return Math.round(Number(n || 0) * 100) / 100; }

    function normCorte(c) {
        return {
            x: norm(c.X ?? c.x),
            y: norm(c.Y ?? c.y),
            w: norm(c.CorteOriginal?.Ancho ?? c.Ancho ?? c.w),
            h: norm(c.CorteOriginal?.Alto ?? c.Alto ?? c.h)
        };
    }

    const ubicNorm = (ubicaciones || []).map(normCorte)
        .sort((a, b) => a.x - b.x || a.y - b.y || a.w - b.w || a.h - b.h);

    window.__dibujosUnicosCounts = window.__dibujosUnicosCounts || new Map();

    const firma = `${norm(anchoLamina)}x${norm(altoLamina)}|` +
        ubicNorm.map(c => `${c.x},${c.y},${c.w},${c.h}`).join(';');

    const prevCount = window.__dibujosUnicosCounts.get(firma) || 0;
    window.__dibujosUnicosCounts.set(firma, prevCount + 1);

    const canvas = document.getElementById(canvasId);
    if (!canvas) return;
    const contenedor = canvas.parentElement.parentElement;
    contenedor.dataset.signature = firma;
    contenedor.dataset.ancho = anchoLamina;
    contenedor.dataset.alto = altoLamina;
    contenedor.dataset.ubicaciones = JSON.stringify(ubicaciones || []);

    // 🔹 ahora usamos el índice en vez de canvasid
    const index = Array.from(document.querySelectorAll('.lamina-canvas-container')).indexOf(contenedor);
    const filaReporte = document.querySelector(`tr[data-index="${index}"]`);
    const cantidadGlobal = filaReporte
        ? parseInt(filaReporte.querySelector("td:nth-child(2)").textContent, 10) || 1
        : 1;
    contenedor.dataset.cantidad = cantidadGlobal;

    const ctx = canvas.getContext("2d");
    const factorEscala = 385 / Number(anchoLamina);
    const marginTop = 190;

    canvas.width = anchoLamina;
    canvas.height = altoLamina + marginTop;
    canvas.style.transformOrigin = "top left";
    canvas.style.transform = `scale(${factorEscala})`;

    if (contenedor?.style) {
        contenedor.style.height = `${(altoLamina + marginTop) * factorEscala + 20}px`;
        contenedor.style.overflow = "visible";
    }

    ctx.clearRect(0, 0, canvas.width, canvas.height);

    // PINTAR FONDO BLANCO
    ctx.fillStyle = "#fff";
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    // Header con medidas y cantidad
    ctx.font = `${24 / factorEscala}px Arial`;
    ctx.fillStyle = "#000";
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";
    ctx.fillText(`${anchoLamina}×${altoLamina} (Cantidad: ${cantidadGlobal})`, anchoLamina / 2, marginTop / 2);

    ctx.save();
    ctx.translate(0, marginTop);
    ctx.lineWidth = 4 / factorEscala;
    ctx.strokeStyle = "#000";
    ctx.strokeRect(0, 0, anchoLamina, altoLamina);

    const colorMap = new Map();
    function colorPastel(w, h) {
        const k = `${w}x${h}`;
        if (!colorMap.has(k)) {
            const hue = Math.floor(Math.random() * 360);
            colorMap.set(k, `hsl(${hue},70%,85%)`);
        }
        return colorMap.get(k);
    }

    ubicNorm.forEach(c => {
        ctx.fillStyle = colorPastel(c.w, c.h);
        ctx.fillRect(c.x, c.y, c.w, c.h);
        ctx.lineWidth = 2 / factorEscala;
        ctx.strokeStyle = "#000";
        ctx.strokeRect(c.x, c.y, c.w, c.h);

        ctx.save();
        ctx.translate(c.x + c.w / 2, c.y + c.h / 2);
        if (c.h > c.w) ctx.rotate(-Math.PI / 2);
        ctx.fillStyle = "#000";
        ctx.textAlign = "center";
        ctx.textBaseline = "middle";
        ctx.fillText(`${c.w}×${c.h}`, 0, 0);
        ctx.restore();
    });

    ctx.restore();
};
window.mostrarReporteDesperdicio = function () {
    const contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));
    let totalArea = 0;
    let totalUsada = 0;
    let totalDesperdicio = 0;
    let totalOriginalLaminas = 0;
    const rows = [];

    contenedores.forEach((div, index) => {
        const ancho = +div.dataset.ancho || 0;
        const alto = +div.dataset.alto || 0;
        let ubicaciones = [];
        try { ubicaciones = JSON.parse(div.dataset.ubicaciones || '[]'); } catch (e) { ubicaciones = []; }
        const cantidad = parseInt(div.dataset.cantidad || '1', 10) || 1;

        const areaLamina = ancho * alto;
        const areaUsadaPorUna = ubicaciones.reduce((s, c) => {
            const w = (c.CorteOriginal && c.CorteOriginal.Ancho) || c.Ancho || 0;
            const h = (c.CorteOriginal && c.CorteOriginal.Alto) || c.Alto || 0;
            return s + (w * h);
        }, 0);
        const desperdicioPorUna = areaLamina - areaUsadaPorUna;
        totalArea += areaLamina * cantidad;
        totalUsada += areaUsadaPorUna * cantidad;
        totalDesperdicio += desperdicioPorUna * cantidad;
        totalOriginalLaminas += cantidad;

        rows.push({ index, ancho, alto, areaLamina, areaUsadaPorUna, desperdicioPorUna, cantidad });
    });

    const pctTotalUso = totalArea > 0 ? totalUsada / totalArea * 100 : 0;
    const pctTotalDesperdicio = totalArea > 0 ? totalDesperdicio / totalArea * 100 : 0;

    let html = '';
    html += `<div style="display:flex; justify-content:space-between; align-items:center;">
                <h3>Reporte de Desperdicio</h3>
                <button onclick="cerrarReporte()" style="background:#e74c3c;color:#fff;border:none;padding:4px 8px;border-radius:4px;cursor:pointer;">X</button>
             </div>`;
    html += `<p><strong>Total láminas:</strong> ${totalOriginalLaminas.toLocaleString()}</p>`;
    html += `<p><strong>Total área:</strong> ${totalArea.toLocaleString()} u²</p>`;
    html += `<p><strong>Uso:</strong> ${totalUsada.toLocaleString()} u² (${pctTotalUso.toFixed(1)}%)</p>`;
    html += `<p><strong>Desperdicio:</strong> ${totalDesperdicio.toLocaleString()} u² (${pctTotalDesperdicio.toFixed(1)}%)</p>`;
    html += `<hr/>`;
    html += `<table class="tabla-proyectos"><thead><tr><th>Lámina</th><th style="text-align:center;">Cantidad</th><th style="text-align:right;">% Uso</th><th style="text-align:right;">% Desperd.</th></tr></thead><tbody>`;

    rows.forEach(r => {
        html += `<tr data-index="${r.index}" style="cursor:pointer;" onclick="window.irALamina(${r.index})">`;
        html += `<td>Lámina ${r.index + 1} (${r.ancho}×${r.alto})</td>`;
        html += `<td style="text-align:center;">${r.cantidad}</td>`;
        html += `<td style="text-align:right;">${((r.areaUsadaPorUna / r.areaLamina) * 100).toFixed(1)}%</td>`;
        html += `<td style="text-align:right;">${((r.desperdicioPorUna / r.areaLamina) * 100).toFixed(1)}%</td>`;
        html += `</tr>`;
    });

    html += `</tbody></table>`;

    const cont = document.getElementById('contenidoReporte');
    if (cont) {
        cont.innerHTML = html;
        cont.parentElement.style.display = 'block'; // mostrar panel
    }
};
window.irALamina = async function (index) {
    const contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));
    const divObjetivo = contenedores[index];
    if (!divObjetivo) return;

    // calcular la página
    const itemsPorPagina = window.__itemsPorPagina || 10;
    const paginaLamina = index >= 0 ? Math.floor(index / itemsPorPagina) : 0;

    // cambiar la página si es necesario
    if (window.__paginaActual !== paginaLamina && typeof window.actualizarVista === 'function') {
        window.__paginaActual = paginaLamina;
        await window.actualizarVista();
    }

    // mostrar y hacer scroll
    divObjetivo.style.display = 'block';
    const canvas = divObjetivo.querySelector('canvas');
    if (canvas) {
        canvas.scrollIntoView({ behavior: 'smooth', block: 'center' });
        canvas.style.transition = 'box-shadow 0.5s';
        canvas.style.boxShadow = '0 0 20px 5px red';
        setTimeout(() => { canvas.style.boxShadow = ''; }, 1500);
    }
};
// Función para cerrar el reporte
function cerrarReporte() {
    const cont = document.getElementById('contenidoReporte');
    if (cont) {
        cont.parentElement.style.display = 'none';
    }
}
