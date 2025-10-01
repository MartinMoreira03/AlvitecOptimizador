
async function exportarPDF() {
    const contenedores = document.querySelectorAll('.lamina-canvas-container');
    if (contenedores.length === 0) {
        alert("No hay resultados para exportar.");
        return;
    }

    const anchoVisualFijo = 450;
    const mmPorPixel = 0.264583;
    const pdfWidth = anchoVisualFijo * mmPorPixel;
    const { jsPDF } = window.jspdf;
    const pdf = new jsPDF("p", "mm", "a4");
    const pageWidth = pdf.internal.pageSize.getWidth();

    // Overlay con barra + botón cancelar
    const overlay = document.createElement("div");
    overlay.style = "position:fixed;top:0;left:0;width:100%;height:100%;background:rgba(0,0,0,.7);display:flex;flex-direction:column;justify-content:center;align-items:center;z-index:9999;color:white;font-size:18px;";
    const progresoTexto = document.createElement("div");
    const progresoInterno = document.createElement("div");
    progresoInterno.style = "width:0%;height:20px;background:#4caf50;transition:width 0.2s";
    const barraProgreso = document.createElement("div");
    barraProgreso.style = "width:80%;height:20px;background:#ccc;border-radius:10px;overflow:hidden;margin-top:10px";
    barraProgreso.appendChild(progresoInterno);
    const btnCancelar = document.createElement("button");
    btnCancelar.textContent = "Cancelar";
    btnCancelar.style = "margin-top:15px;padding:8px 16px;font-size:16px;background:#f44336;color:white;border:none;border-radius:5px;cursor:pointer;";
    overlay.append(progresoTexto, barraProgreso, btnCancelar);
    document.body.appendChild(overlay);

    let cancelado = false;
    btnCancelar.onclick = () => { cancelado = true; btnCancelar.textContent = "Cancelando..."; btnCancelar.disabled = true; };

    let isFirstPage = true;
    const batchSize = 5; // Procesar de 5 en 5 para móviles
    let procesados = 0;

    for (let i = 0; i < contenedores.length; i++) {
        if (cancelado) {
            alert("Exportación cancelada.");
            document.body.removeChild(overlay);
            return;
        }

        const cont = contenedores[i];
        if (!cont.dataset.dibujado) {
            const ancho = parseFloat(cont.dataset.ancho);
            const alto = parseFloat(cont.dataset.alto);
            const ubicaciones = JSON.parse(cont.dataset.ubicaciones);
            const canvasId = cont.dataset.canvasid;
            await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            cont.dataset.dibujado = "true";
        }

        const titulo = cont.querySelector("h4")?.textContent || "";
        const canvas = cont.querySelector("canvas");
        const dataURL = canvas.toDataURL("image/jpeg", 0.8); // Baja calidad

        if (!isFirstPage) pdf.addPage();
        isFirstPage = false;

        pdf.setFontSize(14);
        pdf.text(titulo, pageWidth / 2, 20, { align: 'center' });

        const props = pdf.getImageProperties(dataURL);
        const pdfHeight = (props.height * pdfWidth) / props.width;
        const xCenter = (pageWidth - pdfWidth) / 2;
        pdf.addImage(dataURL, "JPEG", xCenter, 30, pdfWidth, pdfHeight);

        // NO limpiar el canvas ni borrar el dataset
        // canvas.width = canvas.width;
        // delete cont.dataset.dibujado;

        procesados++;
        const porcentaje = Math.round(((i + 1) / contenedores.length) * 100);
        progresoInterno.style.width = porcentaje + "%";
        progresoTexto.textContent = porcentaje + "%";

        if (procesados % batchSize === 0) {
            await new Promise(resolve => setTimeout(resolve, 0));
        }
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

    const anchoVisualFijo = 385;

    // 1) Forzar el dibujado de todos los canvas
    for (const cont of contenedores) {
        if (!cont.dataset.dibujado) {
            const ancho = parseFloat(cont.dataset.ancho);
            const alto = parseFloat(cont.dataset.alto);
            const ubicaciones = JSON.parse(cont.dataset.ubicaciones || "[]");
            const canvasId = cont.dataset.canvasid;
            await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            cont.dataset.dibujado = "true";
        }
    }

    // 2) Crear iframe temporal para imprimir
    const iframe = document.createElement('iframe');
    iframe.style.position = 'absolute';
    iframe.style.width = '0';
    iframe.style.height = '0';
    iframe.style.border = '0';
    document.body.appendChild(iframe);

    const doc = iframe.contentDocument || iframe.contentWindow.document;
    doc.open();
    doc.write(`
        <!doctype html>
        <html>
        <head>
            <meta charset="utf-8"/>
            <title>Imprimir Cortes</title>
            <style>
                body { font-family: Arial, sans-serif; margin: 20px; text-align: center; }
                .lamina-canvas-container { margin-bottom: 30px; page-break-inside: avoid; }
                h4 { margin-bottom: 10px; font-size: 16px; }
                img { width: ${anchoVisualFijo}px; height: auto; border: 1px solid #ccc; display:block; margin: 0 auto; }
            </style>
        </head>
        <body><div id="root"></div></body>
        </html>
    `);
    doc.close();

    const root = doc.getElementById('root');

    // 3) Pasar cada canvas como imagen al iframe
    contenedores.forEach(cont => {
        const titulo = cont.querySelector("h4")?.textContent || "";
        const canvas = cont.querySelector("canvas");

        const tempCanvas = document.createElement("canvas");
        tempCanvas.width = canvas.width;
        tempCanvas.height = canvas.height;
        const ctx = tempCanvas.getContext("2d");
        ctx.drawImage(canvas, 0, 0);

        const dataURL = tempCanvas.toDataURL("image/jpeg", 0.9);

        const wrapper = doc.createElement('div');
        wrapper.className = 'lamina-canvas-container';

        const h4 = doc.createElement('h4');
        h4.textContent = titulo;

        const img = doc.createElement('img');
        img.src = dataURL;

        wrapper.appendChild(h4);
        wrapper.appendChild(img);
        root.appendChild(wrapper);
    });

    // 4) Imprimir y limpiar
    setTimeout(() => {
        iframe.contentWindow.focus();
        iframe.contentWindow.print();
        document.body.removeChild(iframe);
    }, 500);
}




async function exportarImagenes() {
    const contenedores = document.querySelectorAll('.lamina-canvas-container');
    if (contenedores.length === 0) {
        alert("No hay resultados para exportar.");
        return;
    }

    // Overlay con progreso y botón cancelar
    const overlay = document.createElement("div");
    Object.assign(overlay.style, {
        position: "fixed", top: 0, left: 0,
        width: "100%", height: "100%",
        background: "rgba(0,0,0,0.7)",
        display: "flex", flexDirection: "column",
        justifyContent: "center", alignItems: "center",
        zIndex: 9998, color: "white", fontSize: "18px"
    });

    const progresoTexto = document.createElement("div");
    const progresoInterno = document.createElement("div");
    Object.assign(progresoInterno.style, {
        width: "0%", height: "20px",
        background: "#4caf50", transition: "width 0.2s"
    });
    const barraProgreso = document.createElement("div");
    Object.assign(barraProgreso.style, {
        width: "80%", height: "20px",
        background: "#ccc", borderRadius: "10px",
        overflow: "hidden", marginTop: "10px"
    });
    barraProgreso.appendChild(progresoInterno);

    const btnCancelar = document.createElement("button");
    btnCancelar.textContent = "Cancelar";
    Object.assign(btnCancelar.style, {
        marginTop: "15px", padding: "8px 16px",
        fontSize: "16px", background: "#f44336",
        color: "white", border: "none", borderRadius: "5px",
        cursor: "pointer"
    });

    overlay.append(progresoTexto, barraProgreso, btnCancelar);
    document.body.appendChild(overlay);

    let cancelado = false;
    btnCancelar.onclick = () => {
        cancelado = true;
        btnCancelar.textContent = "Cancelando...";
        btnCancelar.disabled = true;
    };

    const zip = new JSZip();
    const miniaturas = [];
    const batchSize = 5; // procesar de 5 en 5 para móviles
    let procesados = 0;

    for (let idx = 0; idx < contenedores.length; idx++) {
        if (cancelado) {
            alert("Exportación cancelada.");
            document.body.removeChild(overlay);
            return;
        }

        const contenedor = contenedores[idx];

        // Dibujar si es necesario
        if (!contenedor.dataset.dibujado) {
            const ancho = parseFloat(contenedor.dataset.ancho);
            const alto = parseFloat(contenedor.dataset.alto);
            const ubicaciones = JSON.parse(contenedor.dataset.ubicaciones);
            const canvasId = contenedor.dataset.canvasid;

            await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
            contenedor.dataset.dibujado = "true";
        }

        const orig = contenedor.querySelector("canvas");
        const titulo = contenedor.querySelector("h4")?.textContent || "";
        const cantidad = contenedor.dataset.cantidad || "1"; // si guardas cantidad en dataset
        const dimensiones = `${orig.width}×${orig.height}`;

        const scale = 0.75;
        const textHeight = 55; // más espacio para 2 líneas
        const wScaled = Math.round(orig.width * scale);
        const hScaled = Math.round(orig.height * scale);

        const temp = document.createElement('canvas');
        temp.width = wScaled;
        temp.height = hScaled + textHeight;
        const ctx = temp.getContext('2d');

        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, temp.width, temp.height);

        ctx.fillStyle = '#000';
        ctx.textAlign = 'center';
        ctx.font = 'bold 16px sans-serif';
        ctx.fillText(titulo, temp.width / 2, 20);
        ctx.font = '14px sans-serif';
        ctx.fillText(`${dimensiones} | Cantidad: ${cantidad}`, temp.width / 2, 40);

        ctx.drawImage(orig, 0, textHeight, wScaled, hScaled);

        // Baja calidad para reducir peso
        const blob = await new Promise(resolve => temp.toBlob(resolve, 'image/jpeg', 0.7));
        zip.file(`imagen_${idx + 1}.jpg`, blob);

        const imgURL = URL.createObjectURL(blob);
        miniaturas.push({ text: titulo, url: imgURL });

        // Liberar memoria
        ctx.clearRect(0, 0, temp.width, temp.height);
        temp.width = 0; temp.height = 0;

        procesados++;
        const pct = Math.round(((idx + 1) / contenedores.length) * 100);
        progresoInterno.style.width = `${pct}%`;
        progresoTexto.textContent = `${pct}%`;

        if (procesados % batchSize === 0) {
            await new Promise(resolve => setTimeout(resolve, 0));
        }
    }

    overlay.remove();

    // Mostrar modal con miniaturas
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
                <button id="btnDescargarZip" style="padding: 10px 20px; background-color: #ffc107; color: #212529; border: none; border-radius: 5px; cursor: pointer;">Descargar ZIP</button>
                <button id="btnCerrarModal" style="padding: 10px 20px; background-color: #dc3545; color: white; border: none; border-radius: 5px; cursor: pointer;">Cerrar</button>
            </div>
            <div id="paginacionControles" style="display: flex; gap: 10px; margin-bottom: 10px;">
                <button id="btnAnterior" style="padding: 5px 10px; background-color: #007bff; color: white; border: none; border-radius: 5px; cursor: pointer;">Anterior</button>
                <span id="paginaActual" style="color: white;">1</span>
                <button id="btnSiguiente" style="padding: 5px 10px; background-color: #007bff; color: white; border: none; border-radius: 5px; cursor: pointer;">Siguiente</button>
            </div>
            <div id="contenedorImagenes" style="display: flex; flex-wrap: wrap; gap: 20px; justify-content: center;"></div>
        `;
        document.body.appendChild(modal);
        document.getElementById('btnCerrarModal').onclick = () => {
            miniaturas.forEach(m => URL.revokeObjectURL(m.url));
            modal.remove();
        };
    }

    const contenedorImagenes = document.getElementById("contenedorImagenes");
    const itemsPorPagina = 12;
    let pagina = 1;
    const totalPaginas = Math.ceil(miniaturas.length / itemsPorPagina);

    const renderPagina = () => {
        contenedorImagenes.innerHTML = "";
        const inicio = (pagina - 1) * itemsPorPagina;
        const fin = inicio + itemsPorPagina;
        miniaturas.slice(inicio, fin).forEach(item => {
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

    document.getElementById("btnAnterior").onclick = () => { if (pagina > 1) { pagina--; renderPagina(); } };
    document.getElementById("btnSiguiente").onclick = () => { if (pagina < totalPaginas) { pagina++; renderPagina(); } };
    renderPagina();

    document.getElementById('btnDescargarZip').onclick = async () => {
        const contenido = await zip.generateAsync({ type: "blob" });
        saveAs(contenido, "imagenes.zip");
    };
}
