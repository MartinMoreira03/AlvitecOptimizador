window.dibujarLamina = function (canvasId, anchoLamina, altoLamina, ubicaciones) {
    const canvas = document.getElementById(canvasId);
    const contenedor = canvas.parentElement;
    const ctx = canvas.getContext("2d");

    const anchoVisualFijo = 385;
    const factorEscala = anchoVisualFijo / anchoLamina;

    canvas.width = anchoLamina;
    canvas.height = altoLamina;

    canvas.style.transformOrigin = "top left";
    canvas.style.transform = `scale(${factorEscala})`;
    contenedor.style.height = `${altoLamina * factorEscala + 20}px`;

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

    ubicaciones.forEach((corte) => {
        const x = corte.X;
        const y = corte.Y;
        const ancho = corte.CorteOriginal.Ancho;
        const alto = corte.CorteOriginal.Alto;

        const baseColor = obtenerColorPastel(ancho, alto);

        ctx.fillStyle = baseColor;
        ctx.fillRect(x, y, ancho, alto);

        ctx.lineWidth = 2 / factorEscala;
        ctx.strokeStyle = "#000";
        ctx.strokeRect(x, y, ancho, alto);

        // Coordenadas centrales
        const centerX = x + ancho / 2;
        const centerY = y + alto / 2;
        const texto = `${ancho}x${alto}`;

        // Guardar estado
        ctx.save();

        // Mover al centro del corte
        ctx.translate(centerX, centerY);

        if (alto > ancho) {
            // Rotar 90 grados si es vertical
            ctx.rotate(-Math.PI / 2);
        }

        ctx.fillStyle = "#000";
        ctx.fillText(texto, 0, 0);

        // Restaurar estado
        ctx.restore();
    });
    mostrarReporteDesperdicio();
    console.log("Dibujando canvas: ", altoLamina, anchoLamina, canvasId, ubicaciones);
};
window.mostrarReporteDesperdicio = function () {
    const laminas = document.querySelectorAll('.lamina-canvas-container');
    let totalArea = 0;
    let totalUsada = 0;
    let totalDesperdicio = 0;
    const rows = [];

    laminas.forEach(div => {
        const ancho = +div.dataset.ancho;
        const alto = +div.dataset.alto;
        const ubicaciones = JSON.parse(div.dataset.ubicaciones);

        const areaLamina = ancho * alto;
        const areaUsada = ubicaciones
            .reduce((s, c) => s + (c.CorteOriginal.Ancho * c.CorteOriginal.Alto), 0);
        const desperdicio = areaLamina - areaUsada;
        const pctDesperdicio = desperdicio / areaLamina * 100;
        const pctUso = areaUsada / areaLamina * 100;

        totalArea += areaLamina;
        totalUsada += areaUsada;
        totalDesperdicio += desperdicio;

        rows.push({
            id: div.dataset.canvasid,
            ancho, alto,
            areaLamina,
            areaUsada,
            desperdicio,
            pctUso,
            pctDesperdicio
        });
    });

    const pctTotalUso = totalUsada / totalArea * 100;
    const pctTotalDesperdicio = totalDesperdicio / totalArea * 100;

    let html = `
        <p><strong>Total área:</strong> ${totalArea.toLocaleString()} u²</p>
        <p><strong>Uso:</strong> ${totalUsada.toLocaleString()} u² (${pctTotalUso.toFixed(1)}%)</p>
        <p><strong>Desperdicio:</strong> ${totalDesperdicio.toLocaleString()} u² (${pctTotalDesperdicio.toFixed(1)}%)</p>
        <hr/>
        <table class="tabla-proyectos">
            <thead>
                <tr>
                    <th>Lámina</th>
                    <th style="text-align:right;">% Uso</th>
                    <th style="text-align:right;">% Desperd.</th>
                </tr>
            </thead>
            <tbody>
    `;

    rows.forEach(r => {
        html += `
            <tr>
                <td>${r.id} (${r.ancho}×${r.alto})</td>
                <td style="text-align:right;">${r.pctUso.toFixed(1)}%</td>
                <td style="text-align:right;">${r.pctDesperdicio.toFixed(1)}%</td>
            </tr>
        `;
    });

    html += `</tbody></table>`;
    document.getElementById('contenidoReporte').innerHTML = html;
};