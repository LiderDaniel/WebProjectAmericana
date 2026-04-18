// Función centralizada para guardar cookies con seguridad
function guardarPreferencia(tema) {
    const hoy = new Date();
    // Expiración de 24 horas
    hoy.setTime(hoy.getTime() + (24 * 60 * 60 * 1000));
    
    // Construcción de la cookie con los requisitos de la consigna
    document.cookie = `preferencia_tema=${tema}; ` +
                      `expires=${hoy.toUTCString()}; ` + 
                      `path=/; ` + 
                      `SameSite=Strict; ` + 
                      (window.location.protocol === 'https:' ? 'Secure;' : '');

    console.log(`Preferencia '${tema}' guardada correctamente.`);
    
    // Opcional: Aplicar el cambio visual de inmediato
    aplicarTema(tema);
}

// Función para leer la cookie al cargar cualquier página
function aplicarTemaDesdeCookie() {
    const nombre = "preferencia_tema=";
    const cookies = document.cookie.split(';');
    for(let i = 0; i < cookies.length; i++) {
        let c = cookies[i].trim();
        if (c.indexOf(nombre) == 0) {
            const tema = c.substring(nombre.length, c.length);
            aplicarTema(tema);
            return;
        }
    }
}

// Lógica visual para cambiar el estilo
function aplicarTema(tema) {
    if(tema === 'oscuro') {
        document.body.style.backgroundColor = "#2c3e50";
        document.body.style.color = "#ecf0f1";
    } else {
        document.body.style.backgroundColor = "#ffffff";
        document.body.style.color = "#000000";
    }
}

// Ejecutar automáticamente al cargar la página
window.onload = aplicarTemaDesdeCookie;