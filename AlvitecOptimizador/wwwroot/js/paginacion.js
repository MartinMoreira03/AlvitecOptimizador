function inicializarPaginacionLaminas(itemsPorPagina = 10) {
    const contenedores = Array.from(document.querySelectorAll('.lamina-canvas-container'));
    let paginaActual = 0;
    const totalPaginas = Math.ceil(contenedores.length / itemsPorPagina);

    const btnFirst = document.getElementById('btn-first');
    const btnPrev = document.getElementById('btn-prev');
    const btnNext = document.getElementById('btn-next');
    const btnLast = document.getElementById('btn-last');
    const spanPaginaActual = document.getElementById('pagina-actual');
    const spanPaginaTotal = document.getElementById('pagina-total');

    // Overlay de carga
    const overlay = document.createElement("div");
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

    async function actualizarVista() {
        overlay.style.display = "flex";

        const inicio = paginaActual * itemsPorPagina;
        const fin = inicio + itemsPorPagina;

        contenedores.forEach((div) => {
            div.style.display = 'none';
        });

        const visibles = contenedores.slice(inicio, fin);

        for (const div of visibles) {
            div.style.display = 'block';

            if (!div.dataset.dibujado) {
                const ancho = parseFloat(div.dataset.ancho);
                const alto = parseFloat(div.dataset.alto);
                const ubicaciones = JSON.parse(div.dataset.ubicaciones);
                const canvasId = div.dataset.canvasid;

                await new Promise(requestAnimationFrame);
                await window.dibujarLamina(canvasId, ancho, alto, ubicaciones);
                div.dataset.dibujado = "true";
            }
        }

        spanPaginaActual.textContent = paginaActual + 1;
        spanPaginaTotal.textContent = totalPaginas;

        // Habilitar/deshabilitar botones
        btnPrev.disabled = paginaActual === 0;
        btnFirst.disabled = paginaActual === 0;
        btnNext.disabled = paginaActual >= totalPaginas - 1;
        btnLast.disabled = paginaActual >= totalPaginas - 1;

        overlay.style.display = "none";
    }

    btnPrev.addEventListener('click', () => {
        if (paginaActual > 0) {
            paginaActual--;
            actualizarVista();
        }
    });

    btnNext.addEventListener('click', () => {
        if (paginaActual < totalPaginas - 1) {
            paginaActual++;
            actualizarVista();
        }
    });

    btnFirst.addEventListener('click', () => {
        if (paginaActual > 0) {
            paginaActual = 0;
            actualizarVista();
        }
    });

    btnLast.addEventListener('click', () => {
        if (paginaActual < totalPaginas - 1) {
            paginaActual = totalPaginas - 1;
            actualizarVista();
        }
    });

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