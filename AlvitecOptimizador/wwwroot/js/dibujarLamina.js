

// function dibujarLamina canvas lamina optimizada 
window.dibujarLamina = function (canvasId, anchoLamina, altoLamina, ubicaciones) {
    // mapas globales para firmas y conteos
    window.__dibujosUnicos = window.__dibujosUnicos || new Map();
    window.__dibujosUnicosCounts = window.__dibujosUnicosCounts || new Map();

    const canvas = document.getElementById(canvasId);
    if (!canvas) return; // por si no existe
    const contenedor = canvas.parentElement;
    const ctx = canvas.getContext("2d");

    // --- crear firma normalizada ---
    function normalizarUbicaciones(ubicaciones) {
        if (!Array.isArray(ubicaciones)) return [];
        const arr = ubicaciones.map(u => {
            const x = Number(u.X) || 0;
            const y = Number(u.Y) || 0;
            const w = Number((u.CorteOriginal && u.CorteOriginal.Ancho) || u.Ancho || 0);
            const h = Number((u.CorteOriginal && u.CorteOriginal.Alto) || u.Alto || 0);
            return { x, y, w, h };
        });
        arr.sort((a, b) => {
            if (a.x !== b.x) return a.x - b.x;
            if (a.y !== b.y) return a.y - b.y;
            if (a.w !== b.w) return a.w - b.w;
            return a.h - b.h;
        });
        return arr;
    }

    const ubicNorm = normalizarUbicaciones(ubicaciones);
    const signature = `${anchoLamina}x${altoLamina}|` + JSON.stringify(ubicNorm);

    // si ya existe una firma igual, aumentar contador y eliminar el duplicado del DOM
    if (window.__dibujosUnicos.has(signature)) {
        try {
            // aumentar contador (si antes no existía, asumir 1)
            const prev = window.__dibujosUnicosCounts.get(signature) || 1;
            window.__dibujosUnicosCounts.set(signature, prev + 1);

            // eliminar/limpiar este contenedor del DOM (igual que antes)
            if (canvas.hasAttribute && canvas.hasAttribute('id')) canvas.removeAttribute('id');

            try { canvas.width = 0; } catch (e) { /* ignore */ }
            try { canvas.height = 0; } catch (e) { /* ignore */ }
            if (canvas.hasAttribute && canvas.hasAttribute('width')) canvas.removeAttribute('width');
            if (canvas.hasAttribute && canvas.hasAttribute('height')) canvas.removeAttribute('height');
            if (canvas.style) { canvas.style.width = ''; canvas.style.height = ''; canvas.style.transform = ''; }

            if (contenedor) {
                if (contenedor.hasAttribute && contenedor.hasAttribute('id')) contenedor.removeAttribute('id');
                if (contenedor.hasAttribute && contenedor.hasAttribute('data-ancho')) contenedor.removeAttribute('data-ancho');
                if (contenedor.hasAttribute && contenedor.hasAttribute('data-alto')) contenedor.removeAttribute('data-alto');
                if (contenedor.hasAttribute && contenedor.hasAttribute('data-ubicaciones')) contenedor.removeAttribute('data-ubicaciones');
            }

            if (contenedor && contenedor.parentNode) {
                contenedor.parentNode.removeChild(contenedor);
            } else if (contenedor && typeof contenedor.remove === 'function') {
                contenedor.remove();
            } else if (canvas && canvas.parentNode) {
                canvas.parentNode.removeChild(canvas);
            }

            console.debug(`Contenedor duplicado eliminado y atributos limpiados (firma: ${signature}).`);
        } catch (err) {
            console.error('Error limpiando/eliminando duplicado:', err);
        }
        // salir sin dibujar
        return;
    }

    // marcar esta firma como dibujada y establecer contador inicial si no existía
    window.__dibujosUnicos.set(signature, canvasId);
    if (!window.__dibujosUnicosCounts.has(signature)) {
        window.__dibujosUnicosCounts.set(signature, 1);
    }

    // guardar la firma en el contenedor para referencia en el reporte
    if (contenedor) {
        try {
            contenedor.dataset.signature = signature;
            // asegúrate de que los dataset originales sigan existiendo
            contenedor.dataset.ancho = anchoLamina;
            contenedor.dataset.alto = altoLamina;
            contenedor.dataset.ubicaciones = JSON.stringify(ubicaciones || []);
            // opcional: canvas id
            contenedor.dataset.canvasid = canvasId;
        } catch (e) {
            // algunos navegadores/entornos pueden fallar con dataset en ciertos nodos, ignorar
        }
    }

    // === resto del dibujo tal como lo tenías ===
    const anchoVisualFijo = 385;
    const factorEscala = anchoVisualFijo / anchoLamina;
    canvas.width = anchoLamina;
    canvas.height = altoLamina;
    canvas.style.transformOrigin = "top left";
    canvas.style.transform = `scale(${factorEscala})`;
    if (contenedor && contenedor.style) contenedor.style.height = `${altoLamina * factorEscala + 20}px`;
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    ctx.fillStyle = "#eee";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.lineWidth = 4 / factorEscala;
    ctx.strokeStyle = "#000";
    ctx.strokeRect(0, 0, anchoLamina, altoLamina);
    ctx.font = `${20 / factorEscala}px Arial`;
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";
    const colorMap = new Map();

    function obtenerColorPastel(ancho, alto) {
        const clave = `${ancho}x${alto}`;
        if (!colorMap.has(clave)) {
            const hue = Math.floor(Math.random() * 360);
            const color = `hsl(${hue}, 70%, 85%)`;
            colorMap.set(clave, color);
        }
        return colorMap.get(clave);
    }

    (ubicaciones || []).forEach((corte) => {
        const x = corte.X;
        const y = corte.Y;
        const ancho = corte.CorteOriginal ? corte.CorteOriginal.Ancho : corte.Ancho;
        const alto = corte.CorteOriginal ? corte.CorteOriginal.Alto : corte.Alto;
        const baseColor = obtenerColorPastel(ancho, alto);
        ctx.fillStyle = baseColor;
        ctx.fillRect(x, y, ancho, alto);
        ctx.lineWidth = 2 / factorEscala;
        ctx.strokeStyle = "#000";
        ctx.strokeRect(x, y, ancho, alto);
        const centerX = x + ancho / 2;
        const centerY = y + alto / 2;
        const texto = `${ancho}x${alto}`;
        ctx.save();
        ctx.translate(centerX, centerY);
        if (alto > ancho) { ctx.rotate(-Math.PI / 2); }
        ctx.fillStyle = "#000";
        ctx.fillText(texto, 0, 0);
        ctx.restore();
    });

    // actualizar reporte (los eliminados ya no aparecerán, pero contamos con los contadores globales)
    mostrarReporteDesperdicio();
};

// reporte mejorado que muestra agrupamientos
window.mostrarReporteDesperdicio = function () {
    const contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));
    let totalArea = 0;
    let totalUsada = 0;
    let totalDesperdicio = 0;
    let totalOriginalLaminas = 0;
    const rows = [];

    contenedores.forEach(div => {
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
        const pctDesperdicio = areaLamina > 0 ? desperdicioPorUna / areaLamina * 100 : 0;
        const pctUso = areaLamina > 0 ? areaUsadaPorUna / areaLamina * 100 : 0;

        // acumular multiplicado por la cantidad de originales
        totalArea += areaLamina * cantidad;
        totalUsada += areaUsadaPorUna * cantidad;
        totalDesperdicio += desperdicioPorUna * cantidad;
        totalOriginalLaminas += cantidad;

        rows.push({
            id: div.dataset.canvasid || '(sin id)',
            ancho, alto,
            areaLamina, areaUsadaPorUna, desperdicioPorUna, pctUso, pctDesperdicio: pctDesperdicio, cantidad
        });
    });

    const uniqueLaminas = rows.length; // filas mostradas
    const pctTotalUso = totalArea > 0 ? totalUsada / totalArea * 100 : 0;
    const pctTotalDesperdicio = totalArea > 0 ? totalDesperdicio / totalArea * 100 : 0;

    let html = '';
    html += `<p><strong>Total láminas:</strong> ${totalOriginalLaminas.toLocaleString()}</p>`;
    html += `<p><strong>Total área:</strong> ${totalArea.toLocaleString()} u²</p>`;
    html += `<p><strong>Uso:</strong> ${totalUsada.toLocaleString()} u² (${pctTotalUso.toFixed(1)}%)</p>`;
    html += `<p><strong>Desperdicio:</strong> ${totalDesperdicio.toLocaleString()} u² (${pctTotalDesperdicio.toFixed(1)}%)</p>`;
    html += `<hr/>`;
    html += `<table class="tabla-proyectos">`;
    html += `<thead><tr><th>Lámina</th><th style="text-align:center;">Cantidad</th><th style="text-align:right;">% Uso</th><th style="text-align:right;">% Desperd.</th></tr></thead>`;
    html += `<tbody>`;

    rows.forEach(r => {
        html += `<tr>`;
        html += `<td>${r.id} (${r.ancho}×${r.alto})</td>`;
        html += `<td style="text-align:center;">${r.cantidad}</td>`;
        html += `<td style="text-align:right;">${r.pctUso.toFixed(1)}%</td>`;
        html += `<td style="text-align:right;">${r.pctDesperdicio.toFixed(1)}%</td>`;
        html += `</tr>`;
    });

    html += `</tbody></table>`;

    const cont = document.getElementById('contenidoReporte');
    if (cont) cont.innerHTML = html;
};