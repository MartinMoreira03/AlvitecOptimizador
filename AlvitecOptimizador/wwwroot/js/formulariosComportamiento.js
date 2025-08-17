
// Funciones para mostrar y cerrar el formulario del proyecto
function mostrarFormulario() {
    cerrarTodosModales();
    document.getElementById("formularioProyecto").style.display = "block";
    document.body.style.overflow = "hidden"; // bloquear scroll al abrir
}

function cerrarFormulario() {
    document.getElementById("formularioProyecto").style.display = "none";
    document.body.style.overflow = "";
}

function toggleVentana() {
    const modal = document.getElementById('ventanaProyectos');
    const isVisible = modal.style.display === "block";
    cerrarTodosModales();

    if (!isVisible) {
        modal.style.display = "block";
        modal.setAttribute('aria-hidden', 'false');
        document.body.style.overflow = 'hidden';
        document.getElementById('buscarProyecto').focus();
        PaginacionProyectos.inicializar(); 
    } else {
        modal.style.display = "none";
        modal.setAttribute('aria-hidden', 'true');
        document.body.style.overflow = '';
    }
}

function filtrarProyectos() {
    PaginacionProyectos.filtrar();
}

function mostrarFormularioEditar(id, nombre, fecha) {
    cerrarTodosModales();
    const modal = document.getElementById("formularioEditarProyecto");
    modal.style.display = "block";
    document.getElementById("proyectoIdEditar").value = id;
    document.getElementById("nombreProyectoEditar").value = nombre;
    document.getElementById("fechaProyectoEditar").value = fecha;
    document.body.style.overflow = "hidden";
}

function cerrarFormularioEditar() {
    document.getElementById("formularioEditarProyecto").style.display = "none";
    document.body.style.overflow = "";
}

function cerrarTodosModales() {
    ["formularioProyecto", "formularioEditarProyecto", "ventanaProyectos"].forEach(id => {
        const el = document.getElementById(id);
        if (el) el.style.display = "none";
    });
    document.body.style.overflow = "";
}

function validarFormulario(event) {
    let erroresFilaIncompleta = false;
    let erroresValorMaximo = false;

    function validarTabla(tablaId, nombresInputs, nombresCampos) {
        const tabla = document.getElementById(tablaId);

        tabla.querySelectorAll('tbody tr').forEach(row => {
            const campos = nombresInputs.map(name => row.querySelector(`input[name^="${name}"]`));
            const algunoLleno = campos.some(campo => campo && campo.value.trim() !== "");

            if (algunoLleno) {
                campos.forEach((campo, i) => {
                    const valor = campo.value.trim();
                    if (!valor) {
                        campo.setCustomValidity(`Debes ingresar el campo ${nombresCampos[i]}.`);
                        erroresFilaIncompleta = true;
                    } else if (
                        (
                            nombresInputs[i] === "CortesAncho" ||
                            nombresInputs[i] === "CortesAlto" ||
                            nombresInputs[i] === "AnchoLamina" ||
                            nombresInputs[i] === "AltoLamina"
                        ) && parseInt(valor) > 5000
                    ) {
                        campo.setCustomValidity(`${nombresCampos[i]} no puede superar los 5000.`);
                        erroresValorMaximo = true;
                    } else {
                        campo.setCustomValidity('');
                    }
                });
            } else {
                campos.forEach(campo => campo.setCustomValidity(''));
            }
        });
    }

    validarTabla("laminasTable", ["AnchoLamina", "AltoLamina", "LaminasCantidad"], ["Ancho", "Alto", "Cantidad"]);
    validarTabla("cortesTable", ["CortesAncho", "CortesAlto", "CortesCantidad"], ["Ancho", "Alto", "Cantidad"]);

    if (erroresFilaIncompleta || erroresValorMaximo) {
        event.preventDefault();
        if (erroresFilaIncompleta) {
            alert("Por favor completa todos los campos de las filas que comienzas a llenar.");
        } else if (erroresValorMaximo) {
            alert("El ancho o alto no puede superar los 5000.");
        }
        return false;
    }

    return true;
}

// Validación dinámica al perder foco (blur)
function validarFila(row, campos, nombresCampos) {
    let algunoLleno = campos.some(campo => campo.value.trim() !== "");

    if (algunoLleno) {
        campos.forEach((campo, i) => {
            const valor = campo.value.trim();
            if (!valor) {
                campo.setCustomValidity(`Debes ingresar el campo ${nombresCampos[i]}.`);
            } else if (
                (
                    campos[i].name.startsWith("CortesAncho") ||
                    campos[i].name.startsWith("CortesAlto") ||
                    campos[i].name.startsWith("AnchoLamina") ||
                    campos[i].name.startsWith("AltoLamina")
                ) && parseInt(valor) > 5000
            ) {
                campo.setCustomValidity(`${nombresCampos[i]} no puede superar los 5000.`);
            } else {
                campo.setCustomValidity('');
            }
        });
    } else {
        campos.forEach(campo => campo.setCustomValidity(''));
    }
}

function agregarEventoBlur(tablaId, nombresInputs, nombresCampos) {
    const tabla = document.getElementById(tablaId);
    tabla.querySelectorAll('input').forEach(input => {
        input.addEventListener("blur", function () {
            const row = input.closest("tr");
            const campos = nombresInputs.map(name => row.querySelector(`input[name^="${name}"]`));
            validarFila(row, campos, nombresCampos);
        });
    });

    // Para inputs nuevos agregados dinámicamente
    tabla.addEventListener("focusin", function (e) {
        if (e.target.tagName.toLowerCase() === "input") {
            e.target.addEventListener("blur", function () {
                const row = e.target.closest("tr");
                const campos = nombresInputs.map(name => row.querySelector(`input[name^="${name}"]`));
                validarFila(row, campos, nombresCampos);
            }, { once: true });
        }
    });
}

// Activar validación dinámica
agregarEventoBlur("cortesTable", ["CortesAncho", "CortesAlto", "CortesCantidad"], ["Ancho", "Alto", "Cantidad"]);
agregarEventoBlur("laminasTable", ["AnchoLamina", "AltoLamina", "LaminasCantidad"], ["Ancho", "Alto", "Cantidad"]);

// Funciones para agregar filas dinámicas
function agregarLamina() {
    const tableBody = document.querySelector("#laminasTable tbody");
    const index = tableBody.querySelectorAll("tr").length;

    const newRow = document.createElement("tr");
    newRow.classList.add("lamina");
    newRow.innerHTML = `
          <td><input min="0" type="number" name="AnchoLamina[${index}]" /></td>
          <td><input min="0" type="number" name="AltoLamina[${index}]" /></td>
          <td><input min="0" type="number" name="LaminasCantidad[${index}]" /></td>
      `;
    tableBody.appendChild(newRow);
}

function agregarCorte() {
    const tableBody = document.querySelector("#cortesTable tbody");
    const index = tableBody.querySelectorAll("tr").length;

    const newRow = document.createElement("tr");
    newRow.classList.add("corte");
    newRow.innerHTML = `
          <td><input type="number" min="0" name="CortesAncho[${index}]" /></td>
          <td><input type="number" min="0" name="CortesAlto[${index}]" /></td>
          <td><input type="number" min="0" name="CortesCantidad[${index}]" /></td>
      `;
    tableBody.appendChild(newRow);
}
function toggleSidebar() {
    const sidebar = document.getElementById('sidebar');
    sidebar.classList.toggle('show');
}

// ventana cortes no ubicados
function toggleNoUbicados() {
    document.getElementById('cortes-no-ubicados')
        .classList.toggle('show');
}
// Cierra al hacer clic fuera
window.addEventListener('click', function (e) {
    const panel = document.getElementById('cortes-no-ubicados');
    if (panel && panel.classList.contains('show') && !panel.contains(e.target)) {
        panel.classList.remove('show');
    }
});
 