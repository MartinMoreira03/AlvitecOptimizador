function inicializarPaginacionLaminas(itemsPorPagina = 10) {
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

    // 1) Obtener todos los contenedores inicialmente y agrupar por signature
    const contenedoresIniciales = Array.from(document.querySelectorAll('.lamina-canvas-container'));
    const grupos = new Map();

    contenedoresIniciales.forEach(div => {
        const ancho = +div.dataset.ancho || 0;
        const alto = +div.dataset.alto || 0;
        let ubicaciones = [];
        try { ubicaciones = JSON.parse(div.dataset.ubicaciones || '[]'); } catch (e) { ubicaciones = []; }

        let signature = div.dataset.signature;
        if (!signature) {
            const norm = normalizarUbicaciones(ubicaciones);
            signature = `${ancho}x${alto}|` + JSON.stringify(norm);
            try { div.dataset.signature = signature; } catch (e) { /* ignore */ }
        }

        if (!grupos.has(signature)) grupos.set(signature, []);
        grupos.get(signature).push(div);
    });

    // 2) Mantener sólo la primera lámina de cada grupo, anotar cantidad y eliminar las demás del DOM
    grupos.forEach((lista, signature) => {
        const cantidad = lista.length;
        const primera = lista[0];
        try {
            primera.dataset.cantidad = `${cantidad}`;      // <--- aquí guardamos la cantidad
            primera.dataset.signature = signature;         // aseguramos signature en el representante
        } catch (e) { /* ignore */ }

        for (let i = 1; i < lista.length; i++) {
            const dup = lista[i];
            try {
                if (dup && dup.parentNode) dup.parentNode.removeChild(dup);
                else if (dup && typeof dup.remove === 'function') dup.remove();
            } catch (e) {
                console.warn('No se pudo eliminar duplicado de la vista:', e);
            }
        }
    });

    // 3) Reconstruir la lista de contenedores reales (únicos) que sí vamos a paginar
    let contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));

    // 4) variables de paginación
    let paginaActual = 0;
    const totalPaginas = Math.max(1, Math.ceil(contenedores.length / itemsPorPagina));

    // obtener elementos del DOM (botones y spans)
    const btnFirst = document.getElementById('btn-first');
    const btnPrev = document.getElementById('btn-prev');
    const btnNext = document.getElementById('btn-next');
    const btnLast = document.getElementById('btn-last');
    const spanPaginaActual = document.getElementById('pagina-actual');
    const spanPaginaTotal = document.getElementById('pagina-total');

    // overlay (si no existe, crear)
    let overlay = document.getElementById('overlay-cargando-laminas');
    if (!overlay) {
        overlay = document.createElement("div");
        overlay.id = 'overlay-cargando-laminas';
        Object.assign(overlay.style, {
            position: "fixed", top: 0, left: 0,
            width: "100%", height: "100%",
            background: "rgba(0,0,0,0.6)",
            display: "flex", justifyContent: "center", alignItems: "center",
            color: "#fff", fontSize: "20px", zIndex: 9999,
            display: "none"
        });
        overlay.textContent = "Cargando láminas...";
        document.body.appendChild(overlay);
    }

    // Actualizar reporte después de agrupar (así el reporte usa data-cantidad)
    if (typeof window.mostrarReporteDesperdicio === 'function') {
        try { window.mostrarReporteDesperdicio(); } catch (e) { console.warn('mostrarReporteDesperdicio falló:', e); }
    }

    async function actualizarVista() {
        overlay.style.display = "flex";

        // recalc contenedores por si algo cambió en el DOM
        contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));

        const inicio = paginaActual * itemsPorPagina;
        const fin = inicio + itemsPorPagina;

        // ocultar todo
        contenedores.forEach((div) => {
            div.style.display = 'none';
        });

        // mostrar sólo los representantes de esta página
        const visibles = contenedores.slice(inicio, fin);

        for (const div of visibles) {
            div.style.display = 'block';

            if (!div.dataset.dibujado) {
                const ancho = parseFloat(div.dataset.ancho);
                const alto = parseFloat(div.dataset.alto);
                const ubicaciones = JSON.parse(div.dataset.ubicaciones || '[]');
                const canvasId = div.dataset.canvasid;

                await new Promise(requestAnimationFrame);
                try {
                    await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
                } catch (e) {
                    // dibujarLamina puede ser sync; ignorar error de await
                    try { window.dibujarLamina(canvasId, ancho, alto, ubicaciones); } catch (err) { console.error(err); }
                }
                div.dataset.dibujado = "true";
            }
        }

        // indicadores
        if (spanPaginaActual) spanPaginaActual.textContent = (paginaActual + 1).toString();
        if (spanPaginaTotal) spanPaginaTotal.textContent = totalPaginas.toString();

        if (btnPrev) btnPrev.disabled = paginaActual === 0;
        if (btnFirst) btnFirst.disabled = paginaActual === 0;
        if (btnNext) btnNext.disabled = paginaActual >= totalPaginas - 1;
        if (btnLast) btnLast.disabled = paginaActual >= totalPaginas - 1;

        overlay.style.display = "none";
    }

    if (btnPrev) btnPrev.addEventListener('click', () => { if (paginaActual > 0) { paginaActual--; actualizarVista(); } });
    if (btnNext) btnNext.addEventListener('click', () => { if (paginaActual < totalPaginas - 1) { paginaActual++; actualizarVista(); } });
    if (btnFirst) btnFirst.addEventListener('click', () => { if (paginaActual > 0) { paginaActual = 0; actualizarVista(); } });
    if (btnLast) btnLast.addEventListener('click', () => { if (paginaActual < totalPaginas - 1) { paginaActual = totalPaginas - 1; actualizarVista(); } });

    // Primera carga
    actualizarVista();
}

window.inicializarPaginacionLaminas = inicializarPaginacionLaminas;


window.PaginacionProyectos = (function () {
    let _paginaActual = 1;
    const _itemsPorPagina = 5;
    let _totalPaginas = 1;

    function _actualizarPaginacion() {
        const tabla = document.getElementById('listaProyectos');
        const filasTodas = Array.from(tabla.getElementsByTagName('tr'));
        const filasVisibles = filasTodas.filter(fila => fila.dataset.visible !== "false");

        _totalPaginas = Math.ceil(filasVisibles.length / _itemsPorPagina);
        if (_paginaActual > _totalPaginas) _paginaActual = _totalPaginas || 1;

        filasTodas.forEach(fila => {
            fila.style.display = "none";
        });

        const inicio = (_paginaActual - 1) * _itemsPorPagina;
        const fin = inicio + _itemsPorPagina;
        filasVisibles.slice(inicio, fin).forEach(fila => {
            fila.style.display = "";
        });

        document.getElementById('pagina-actual-proyectos').textContent = _totalPaginas === 0 ? 0 : _paginaActual;
        document.getElementById('pagina-total-proyectos').textContent = _totalPaginas;

        _actualizarBotones();
    }

    function _actualizarBotones() {
        document.getElementById('btn-first-proyectos').disabled = _paginaActual === 1;
        document.getElementById('btn-prev-proyectos').disabled = _paginaActual === 1;
        document.getElementById('btn-next-proyectos').disabled = _paginaActual === _totalPaginas || _totalPaginas === 0;
        document.getElementById('btn-last-proyectos').disabled = _paginaActual === _totalPaginas || _totalPaginas === 0;
    }

    function _agregarEventos() {
        document.getElementById('btn-first-proyectos').addEventListener('click', () => {
            _paginaActual = 1;
            _actualizarPaginacion();
        });

        document.getElementById('btn-prev-proyectos').addEventListener('click', () => {
            if (_paginaActual > 1) {
                _paginaActual--;
                _actualizarPaginacion();
            }
        });

        document.getElementById('btn-next-proyectos').addEventListener('click', () => {
            if (_paginaActual < _totalPaginas) {
                _paginaActual++;
                _actualizarPaginacion();
            }
        });

        document.getElementById('btn-last-proyectos').addEventListener('click', () => {
            _paginaActual = _totalPaginas;
            _actualizarPaginacion();
        });
    }

    function filtrar() {
        const inputNombre = document.getElementById('buscarProyecto').value.toLowerCase();
        const filtroFecha = document.getElementById('filtroFecha').value;
        const orden = document.getElementById('ordenarPor').value;

        const tabla = document.getElementById('listaProyectos');
        const filas = Array.from(tabla.getElementsByTagName('tr'));

        // Filtrar por nombre y fecha
        filas.forEach(fila => {
            const nombre = fila.getElementsByTagName('td')[0].textContent.toLowerCase();
            const fecha = fila.getElementsByTagName('td')[1].textContent;

            let visible = nombre.includes(inputNombre);

            if (filtroFecha) {
                visible = visible && fecha === filtroFecha;
            }

            fila.dataset.visible = visible ? "true" : "false";
        });

        // Ordenar
        const filasFiltradas = filas.filter(fila => fila.dataset.visible === "true");
        if (orden === "nombre") {
            filasFiltradas.sort((a, b) => {
                const n1 = a.getElementsByTagName('td')[0].textContent.toLowerCase();
                const n2 = b.getElementsByTagName('td')[0].textContent.toLowerCase();
                return n1.localeCompare(n2);
            });
        } else if (orden === "fecha") {
            filasFiltradas.sort((a, b) => {
                const f1 = a.getElementsByTagName('td')[1].textContent;
                const f2 = b.getElementsByTagName('td')[1].textContent;
                return f2.localeCompare(f1); // Descendente (más reciente primero)
            });
        }

        // Reordenar en el DOM
        filasFiltradas.forEach(fila => tabla.appendChild(fila));

        _paginaActual = 1;
        _actualizarPaginacion();
    }

    function inicializar() {
        const tabla = document.getElementById('listaProyectos');
        const filas = Array.from(tabla.getElementsByTagName('tr'));
        filas.forEach(fila => fila.dataset.visible = "true");
        _paginaActual = 1;
        _agregarEventos();
        _actualizarPaginacion();
    }

    return {
        inicializar: inicializar,
        filtrar: filtrar
    };
})();