
async function exportarPDF() {
    const contenedores = document.querySelectorAll('.lamina-canvas-container');
    if (contenedores.length === 0) {
        alert("No hay resultados para exportar.");
        return;
    }

    const anchoVisualFijo = 450;
    const mmPorPixel = 0.264583;
    const pdfWidth = anchoVisualFijo * mmPorPixel;

    const overlay = document.createElement("div");
    Object.assign(overlay.style, {
        position: "fixed", top: 0, left: 0,
        width: "100%", height: "100%",
        background: "rgba(0,0,0,0.7)",
        display: "flex", justifyContent: "center",
        alignItems: "center", flexDirection: "column",
        zIndex: 9999
    });

    const progresoTexto = document.createElement("div");
    progresoTexto.style.color = "white";
    progresoTexto.style.marginBottom = "10px";
    progresoTexto.textContent = "0%";

    const barraProgreso = document.createElement("div");
    Object.assign(barraProgreso.style, {
        width: "80%", height: "20px",
        background: "#ccc", borderRadius: "10px",
        overflow: "hidden"
    });

    const progresoInterno = document.createElement("div");
    Object.assign(progresoInterno.style, {
        width: "0%", height: "100%",
        background: "#4caf50", transition: "width 0.2s"
    });

    barraProgreso.appendChild(progresoInterno);

    // Botón Cancelar
    const botonCancelar = document.createElement("button");
    botonCancelar.textContent = "Cancelar";
    Object.assign(botonCancelar.style, {
        marginTop: "15px",
        padding: "8px 16px",
        fontSize: "16px",
        cursor: "pointer",
        borderRadius: "5px",
        border: "none",
        backgroundColor: "#f44336",
        color: "white"
    });

    overlay.appendChild(progresoTexto);
    overlay.appendChild(barraProgreso);
    overlay.appendChild(botonCancelar);
    document.body.appendChild(overlay);

    let cancelado = false;
    botonCancelar.onclick = () => {
        cancelado = true;
        botonCancelar.disabled = true;
        botonCancelar.textContent = "Cancelando...";
    };

    const { jsPDF } = window.jspdf;
    const pdf = new jsPDF("p", "mm", "a4");
    const pageWidth = pdf.internal.pageSize.getWidth();
    let isFirstPage = true;

    for (let i = 0; i < contenedores.length; i++) {
        if (cancelado) {
            alert("Exportación cancelada.");
            document.body.removeChild(overlay);
            return; // Sale de la función sin guardar PDF
        }

        const cont = contenedores[i];
        if (!cont.dataset.dibujado) {
            const ancho = parseFloat(cont.dataset.ancho);
            const alto = parseFloat(cont.dataset.alto);
            const ubicaciones = JSON.parse(cont.dataset.ubicaciones);
            const canvasId = cont.dataset.canvasid;
            window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            cont.dataset.dibujado = "true";
        }

        const titulo = cont.querySelector("h4")?.textContent || "Sin título";
        const canvas = cont.querySelector("canvas");
        const dataURL = canvas.toDataURL("image/jpeg", 0.0);

        if (!isFirstPage) pdf.addPage();
        isFirstPage = false;

        pdf.setFontSize(14);
        pdf.text(titulo, pageWidth / 2, 20, { align: 'center' });

        const props = pdf.getImageProperties(dataURL);
        const pdfHeight = (props.height * pdfWidth) / props.width;
        const xCenter = (pageWidth - pdfWidth) / 2;
        pdf.addImage(dataURL, "JPEG", xCenter, 30, pdfWidth, pdfHeight);

        const porcentaje = Math.round(((i + 1) / contenedores.length) * 100);
        progresoInterno.style.width = porcentaje + "%";
        progresoTexto.textContent = porcentaje + "%";

        await new Promise(requestAnimationFrame);
    }

    pdf.save("Cortes_Optimizacion.pdf");
    document.body.removeChild(overlay);
}
async function imprimirCortes() {
    const contenedores = document.querySelectorAll('.lamina-canvas-container');
    if (contenedores.length === 0) {
        alert("No hay resultados para imprimir.");
        return;
    }

    // === Ancho fijo para impresión ===
    const anchoVisualFijo = 450; // px

    const ventana = window.open('', '_blank');
    ventana.document.write(`
        <html>
        <head>
            <title>Imprimir Cortes</title>
            <style>
                body {
                    font-family: Arial, sans-serif;
                    margin: 20px;
                    text-align: center;
                }
                .lamina-canvas-container {
                    margin-bottom: 30px;
                    page-break-inside: avoid;
                }
                h4 {
                    margin-bottom: 10px;
                    font-size: 16px;
                }
                img {
                    width: ${anchoVisualFijo}px;
                    height: auto;
                    border: 1px solid #ccc;
                }
            </style>
        </head>
        <body>
    `);

    for (const cont of contenedores) {
        if (!cont.dataset.dibujado) {
            const ancho = parseFloat(cont.dataset.ancho);
            const alto = parseFloat(cont.dataset.alto);
            const ubicaciones = JSON.parse(cont.dataset.ubicaciones);
            const canvasId = cont.dataset.canvasid;
            await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            cont.dataset.dibujado = "true";
        }

        const tituloHTML = cont.querySelector("h4").outerHTML;
        const canvas = cont.querySelector("canvas");
        const dataURL = canvas.toDataURL("image/jpeg", 0.0);

        ventana.document.write(`
            <div class="lamina-canvas-container">
                ${tituloHTML}
                <img src="${dataURL}" alt="Lámina optimizada"/>
            </div>
        `);
    }

    ventana.document.write(`</body></html>`);
    ventana.document.close();

    ventana.onload = () => {
        ventana.focus();
        ventana.print();
    };
}

async function exportarImagenes() {
    const contenedores = document.querySelectorAll('.lamina-canvas-container');

    if (contenedores.length === 0) {
        alert("No hay resultados para exportar.");
        return;
    }

    // Overlay de progreso
    const overlay = document.createElement("div");
    Object.assign(overlay.style, {
        position: "fixed", top: 0, left: 0,
        width: "100%", height: "100%",
        background: "rgba(0,0,0,0.7)",
        display: "flex", flexDirection: "column",
        justifyContent: "center", alignItems: "center",
        zIndex: 9998
    });

    const progresoTexto = document.createElement("div");
    Object.assign(progresoTexto.style, { color: "white", marginBottom: "10px" });
    progresoTexto.textContent = "0%";

    const barraProgreso = document.createElement("div");
    Object.assign(barraProgreso.style, {
        width: "80%", height: "20px",
        background: "#ccc", borderRadius: "10px",
        overflow: "hidden"
    });

    const progresoInterno = document.createElement("div");
    Object.assign(progresoInterno.style, {
        width: "0%", height: "100%",
        background: "#4caf50", transition: "width 0.2s"
    });

    barraProgreso.appendChild(progresoInterno);
    overlay.append(progresoTexto, barraProgreso);
    document.body.appendChild(overlay);

    // Modal
    let modal = document.getElementById("modalImagenes");
    if (!modal) {
        modal = document.createElement("div");
        modal.id = "modalImagenes";
        Object.assign(modal.style, {
            position: "fixed", top: "0", left: "0",
            width: "100vw", height: "100vh",
            backgroundColor: "rgba(0,0,0,0.6)",
            display: "flex", flexDirection: "column",
            alignItems: "center", overflowY: "auto",
            zIndex: 9999, paddingTop: "20px"
        });
        modal.innerHTML = `
            <div style="display: flex; gap: 10px; align-items: center; margin-bottom: 20px;">
                <button id="btnDescargarZip" style="padding: 10px 20px;">Descargar ZIP</button>
                <button id="btnCerrarModal" style="padding: 10px 20px;">Cerrar</button>
            </div>
            <div id="paginacionControles" style="display: flex; gap: 10px; margin-bottom: 10px;">
                <button id="btnAnterior" style="padding: 5px 10px;">Anterior</button>
                <span id="paginaActual" style="color: white;">1</span>
                <button id="btnSiguiente" style="padding: 5px 10px;">Siguiente</button>
            </div>
            <div id="contenedorImagenes" style="display: flex; flex-wrap: wrap; gap: 20px; justify-content: center;"></div>
        `;
        document.body.appendChild(modal);
        document.getElementById('btnCerrarModal').onclick = () => modal.remove();
    }

    const contenedorImagenes = document.getElementById("contenedorImagenes");
    contenedorImagenes.innerHTML = "";

    const zip = new JSZip();
    const miniaturas = [];

    for (let idx = 0; idx < contenedores.length; idx++) {
        const contenedor = contenedores[idx];

        // Verificar y dibujar si es necesario
        if (!contenedor.dataset.dibujado) {
            const ancho = parseFloat(contenedor.dataset.ancho);
            const alto = parseFloat(contenedor.dataset.alto);
            const ubicaciones = JSON.parse(contenedor.dataset.ubicaciones);
            const canvasId = contenedor.dataset.canvasid;

            await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            contenedor.dataset.dibujado = "true";
        }

        const orig = contenedor.querySelector("canvas");
        const scale = 0.75;
        const textHeight = 25;
        const wScaled = Math.round(orig.width * scale);
        const hScaled = Math.round(orig.height * scale);

        const temp = document.createElement('canvas');
        temp.width = wScaled;
        temp.height = hScaled + textHeight;
        const ctx = temp.getContext('2d');

        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, temp.width, temp.height);

        const text = `${orig.width}×${orig.height}`;
        ctx.fillStyle = '#000';
        ctx.font = 'bold 14px sans-serif';
        ctx.textBaseline = 'middle';
        ctx.fillText(text, 5, textHeight / 2);

        ctx.drawImage(orig, 0, textHeight, wScaled, hScaled);

        const blob = await new Promise(resolve => temp.toBlob(resolve, 'image/png'));
        zip.file(`imagen_${idx + 1}.png`, blob);

        const imgURL = URL.createObjectURL(blob);
        miniaturas.push({
            text,
            url: imgURL
        });

        const pct = Math.round(((idx + 1) / contenedores.length) * 100);
        progresoInterno.style.width = `${pct}%`;
        progresoTexto.textContent = `${pct}%`;
    }

    overlay.remove();

    // Paginación
    const itemsPorPagina = 12;
    let pagina = 1;
    const totalPaginas = Math.ceil(miniaturas.length / itemsPorPagina);

    const renderPagina = () => {
        contenedorImagenes.innerHTML = "";
        const inicio = (pagina - 1) * itemsPorPagina;
        const fin = inicio + itemsPorPagina;
        const paginaActual = miniaturas.slice(inicio, fin);

        paginaActual.forEach(item => {
            const wrapper = document.createElement('div');
            wrapper.style.textAlign = 'center';

            const label = document.createElement('div');
            label.textContent = item.text;
            label.style.color = '#fff';
            label.style.marginBottom = '5px';

            const img = document.createElement('img');
            img.src = item.url;
            img.style.maxWidth = '225px';
            img.style.border = '1px solid #fff';
            img.style.borderRadius = '4px';

            wrapper.append(label, img);
            contenedorImagenes.appendChild(wrapper);
        });

        document.getElementById("paginaActual").textContent = `${pagina} / ${totalPaginas}`;
    };

    document.getElementById("btnAnterior").onclick = () => {
        if (pagina > 1) {
            pagina--;
            renderPagina();
        }
    };

    document.getElementById("btnSiguiente").onclick = () => {
        if (pagina < totalPaginas) {
            pagina++;
            renderPagina();
        }
    };

    renderPagina();

    // Descargar ZIP
    document.getElementById('btnDescargarZip').onclick = async () => {
        const contenido = await zip.generateAsync({ type: "blob" });
        saveAs(contenido, "imagenes.zip");
    };
}
