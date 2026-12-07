mergeInto(LibraryManager.library, {
  $StreetEstudioWeb__deps: ["$FS"],
  $StreetEstudioWeb: {
    sesion: null,
    canvas: null,
    serial: 0,
    entradas: {},
    audios: {},
    maxAudio: 64 * 1024 * 1024,
    maxMuestras: 32 * 1024 * 1024,

    conectar: function () {
      var canvas = Module.canvas;
      if (!canvas || canvas === this.canvas) return;

      this.canvas = canvas;
      var estudio = this;
      function estaDentro(evento, zona) {
        var rect = canvas.getBoundingClientRect();
        if (!zona || rect.width <= 0 || rect.height <= 0) return false;
        var x = (evento.clientX - rect.left) / rect.width;
        var y = (evento.clientY - rect.top) / rect.height;
        return x >= zona[0] && x <= zona[2] && y >= zona[1] && y <= zona[3];
      }

      // Usa el clic del navegador para que el selector conserve el gesto del usuario.
      canvas.addEventListener("click", function (evento) {
        var sesion = estudio.sesion;
        if (!sesion || evento.button !== 0) return;
        if (estaDentro(evento, sesion.zonas[1])) estudio.elegir(false);
        else if (estaDentro(evento, sesion.zonas[2])) estudio.elegir(true);
      }, true);

      canvas.addEventListener("dragover", function (evento) {
        var datos = evento.dataTransfer;
        if (!datos || Array.prototype.indexOf.call(datos.types, "Files") < 0) return;
        evento.preventDefault();
        var sesion = estudio.sesion;
        datos.dropEffect = sesion && !sesion.ocupada && estaDentro(evento, sesion.zonas[0])
          ? "copy" : "none";
      });

      canvas.addEventListener("drop", function (evento) {
        var datos = evento.dataTransfer;
        if (!datos || (!datos.files.length && Array.prototype.indexOf.call(datos.types, "Files") < 0)) return;
        evento.preventDefault();
        var sesion = estudio.sesion;
        if (!sesion || sesion.ocupada || sesion.resultado || !estaDentro(evento, sesion.zonas[0])) return;
        estudio.recibir(sesion, estudio.archivosSoltados(datos));
      });
    },

    elegir: function (carpeta) {
      var sesion = this.sesion;
      if (!sesion || sesion.entrada || sesion.ocupada || sesion.resultado) return;
      var input = document.createElement("input");
      input.type = "file";
      input.multiple = true;
      input.style.display = "none";
      if (carpeta) {
        if (!("webkitdirectory" in input)) {
          sesion.resultado = "Selecciona mapas.json y su audio juntos con Importar audio.";
          return;
        }
        input.webkitdirectory = true;
      } else {
        input.accept = ".mp3,.wav,.ogg,.json";
      }
      sesion.entrada = input;
      document.body.appendChild(input);
      var estudio = this;

      function limpiar() {
        sesion.entrada = null;
        input.remove();
      }
      input.addEventListener("cancel", limpiar, { once: true });
      input.addEventListener("change", function () {
        var archivos = Array.prototype.slice.call(input.files);
        limpiar();
        if (carpeta) {
          archivos = archivos.filter(function (archivo) {
            return archivo.webkitRelativePath.split("/").length === 2;
          });
        }
        if (estudio.sesion === sesion) estudio.recibir(sesion, Promise.resolve(archivos));
      }, { once: true });
      try {
        if (input.showPicker) input.showPicker();
        else input.click();
      } catch (error) {
        limpiar();
        sesion.resultado = "No se abrió el selector. Haz clic en Importar audio o suelta el archivo aquí.";
      }
    },

    archivosSoltados: function (datos) {
      var items = Array.prototype.slice.call(datos.items || []);
      var entradas = items.filter(function (item) { return item.kind === "file"; }).map(function (item) {
        var obtener = item.getAsEntry || item.webkitGetAsEntry;
        return obtener ? obtener.call(item) : null;
      });
      var carpetas = entradas.filter(function (entrada) { return entrada && entrada.isDirectory; });
      if (carpetas.length === 0) return Promise.resolve(Array.prototype.slice.call(datos.files));
      if (entradas.length !== 1) return Promise.reject(new Error("Suelta una sola carpeta de mapa."));

      var lector = carpetas[0].createReader();
      var archivos = [];
      return new Promise(function (resolver, rechazar) {
        function leer() {
          lector.readEntries(function (lote) {
            if (lote.length === 0) {
              var abrir = archivos.map(function (entrada) {
                return new Promise(function (exito, fallo) { entrada.file(exito, fallo); });
              });
              resolver(Promise.all(abrir));
              return;
            }
            lote.forEach(function (entrada) {
              if (entrada.isFile && /^(mapas\.json|audio\.(mp3|wav|ogg))$/i.test(entrada.name))
                archivos.push(entrada);
            });
            leer();
          }, rechazar);
        }
        leer();
      });
    },

    recibir: function (sesion, archivos) {
      var estudio = this;
      sesion.ocupada = true;
      archivos.then(function (lista) {
        var mapas = lista.filter(function (archivo) { return /^mapas\.json$/i.test(archivo.name); });
        var sonidos = lista.filter(function (archivo) { return /\.(mp3|wav|ogg)$/i.test(archivo.name); });
        if (mapas.length > 0) {
          sonidos = sonidos.filter(function (archivo) { return /^audio\./i.test(archivo.name); });
          if (mapas.length !== 1 || sonidos.length !== 1)
            throw new Error("El mapa necesita mapas.json y su archivo audio.mp3, audio.wav o audio.ogg.");
          if (mapas[0].size > 4 * 1024 * 1024) throw new Error("El archivo mapas.json es demasiado grande.");
        } else if (sonidos.length !== 1 || lista.length !== 1) {
          throw new Error("Elige un MP3, WAV u OGG, o una carpeta con mapas.json y su audio.");
        }

        var audio = sonidos[0];
        if (audio.size > estudio.maxAudio) throw new Error("El audio supera los 64 MB. Prueba con un tramo más corto.");
        var nombreAudio = mapas.length ? audio.name.toLowerCase() : audio.name.replace(/[\\/]/g, "_");
        var lecturas = [audio.arrayBuffer()];
        if (mapas.length) lecturas.push(mapas[0].arrayBuffer());
        return Promise.all(lecturas).then(function (datos) {
          if (estudio.sesion !== sesion) return;

          var carpeta = "/tmp/streetxpedition-" + (++estudio.serial);
          var archivoAudio = carpeta + "/" + nombreAudio;
          var archivoMapa = carpeta + "/mapas.json";
          var ruta = datos.length === 2 ? archivoMapa : archivoAudio;
          FS.mkdir(carpeta);
          estudio.entradas[ruta] = { carpeta: carpeta, archivos: [archivoAudio] };
          try {
            FS.writeFile(archivoAudio, new Uint8Array(datos[0]));
            if (datos.length === 2) {
              FS.writeFile(archivoMapa, new Uint8Array(datos[1]));
              estudio.entradas[ruta].archivos.push(archivoMapa);
            }
          } catch (error) {
            estudio.liberarEntrada(ruta);
            throw error;
          }
          sesion.resultado = ruta;
        });
      }).catch(function (error) {
        if (estudio.sesion !== sesion) return;
        sesion.resultado = error instanceof Error && error.message && !error.errno
          ? error.message : "No se pudieron leer los archivos que seleccionaste.";
      }).then(function () {
        sesion.ocupada = false;
      });
    },

    liberarEntrada: function (ruta) {
      var entrada = this.entradas[ruta];
      if (!entrada) return;
      delete this.entradas[ruta];
      entrada.archivos.forEach(function (archivo) {
        if (FS.analyzePath(archivo).exists) FS.unlink(archivo);
      });
      FS.rmdir(entrada.carpeta);
    }
  },

  StreetWebZona__deps: ["$StreetEstudioWeb"],
  StreetWebZona: function (zona, izquierda, arriba, derecha, abajo) {
    StreetEstudioWeb.conectar();
    if (!StreetEstudioWeb.sesion) {
      StreetEstudioWeb.sesion = { zonas: [], entrada: null, ocupada: false, resultado: null };
    }
    StreetEstudioWeb.sesion.zonas[zona] = [izquierda, arriba, derecha, abajo];
  },

  StreetWebElegir__deps: ["$StreetEstudioWeb"],
  StreetWebElegir: function (carpeta) {
    StreetEstudioWeb.elegir(!!carpeta);
  },

  StreetWebTomar__deps: ["$StreetEstudioWeb", "$lengthBytesUTF8", "$stringToUTF8", "malloc"],
  StreetWebTomar: function () {
    var sesion = StreetEstudioWeb.sesion;
    if (!sesion || !sesion.resultado) return 0;
    var resultado = sesion.resultado;
    var longitud = lengthBytesUTF8(resultado) + 1;
    var ptr = _malloc(longitud);
    stringToUTF8(resultado, ptr, longitud);
    sesion.resultado = null;
    return ptr;
  },

  StreetWebCerrarSelector__deps: ["$StreetEstudioWeb"],
  StreetWebCerrarSelector: function () {
    var sesion = StreetEstudioWeb.sesion;
    if (!sesion) return;
    StreetEstudioWeb.sesion = null;
    if (sesion.entrada) sesion.entrada.remove();
    if (sesion.resultado && sesion.resultado.charAt(0) === "/")
      StreetEstudioWeb.liberarEntrada(sesion.resultado);
  },

  StreetWebLiberarImportacion__deps: ["$StreetEstudioWeb", "$UTF8ToString"],
  StreetWebLiberarImportacion: function (ruta) {
    StreetEstudioWeb.liberarEntrada(UTF8ToString(ruta));
  },

  StreetWebDecodificar__deps: ["$StreetEstudioWeb", "$UTF8ToString"],
  StreetWebDecodificar: function (ruta) {
    var estudio = StreetEstudioWeb;
    var id = ++estudio.serial;
    var carga = { estado: 0, audio: null };
    estudio.audios[id] = carga;
    carga.vencimiento = setTimeout(function () { delete estudio.audios[id]; }, 60000);

    var path = UTF8ToString(ruta);
    if (!FS.analyzePath(path).exists) {
      carga.estado = -3;
      return id;
    }
    try {
      if (FS.stat(path).size > estudio.maxAudio) {
        carga.estado = -2;
        return id;
      }

      var Contexto = window.OfflineAudioContext || window.webkitOfflineAudioContext;
      var contexto = new Contexto(1, 1, 44100);
      var bytes = FS.readFile(path);
      var buffer = bytes.buffer;
      if (bytes.byteLength !== buffer.byteLength) {
        buffer = buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength);
      }
      contexto.decodeAudioData(buffer).then(function (audio) {
        if (!estudio.audios[id]) return;
        if (audio.length < 1 || audio.numberOfChannels < 1 || audio.numberOfChannels > 2) {
          carga.estado = -1;
          return;
        }
        if (audio.length * audio.numberOfChannels > estudio.maxMuestras) {
          carga.estado = -2;
          return;
        }
        carga.audio = audio;
        carga.estado = audio.length;
      }, function () {
        carga.estado = -1;
      });
    } catch (error) {
      carga.estado = -1;
    }
    return id;
  },

  StreetWebDatosAudio__deps: ["$StreetEstudioWeb"],
  StreetWebDatosAudio: function (id, canales, frecuencia) {
    var carga = StreetEstudioWeb.audios[id];
    if (!carga) return -1;
    if (carga.estado > 0) {
      HEAP32[canales >> 2] = carga.audio.numberOfChannels;
      HEAP32[frecuencia >> 2] = carga.audio.sampleRate;
    }
    return carga.estado;
  },

  StreetWebCopiarAudio__deps: ["$StreetEstudioWeb"],
  StreetWebCopiarAudio: function (id, destino, onda, cantidadPicos) {
    var carga = StreetEstudioWeb.audios[id];
    if (!carga || !carga.audio) return 0;
    var audio = carga.audio;
    var canales = audio.numberOfChannels;
    var izquierda = audio.getChannelData(0);
    var inicio = destino >> 2;
    var salida = HEAPF32.subarray(inicio, inicio + audio.length * canales);
    if (canales === 1) {
      salida.set(izquierda);
    } else {
      var derecha = audio.getChannelData(1);
      for (var i = 0; i < audio.length; i++) {
        salida[2 * i] = izquierda[i];
        salida[2 * i + 1] = derecha[i];
      }
    }

    for (var p = 0; p < cantidadPicos; p++) {
      var desde = Math.floor(p * audio.length / cantidadPicos);
      var hasta = Math.max(desde + 1, Math.floor((p + 1) * audio.length / cantidadPicos));
      var pico = 0;
      for (var j = desde * canales; j < hasta * canales; j++) {
        pico = Math.max(pico, Math.abs(salida[j]));
      }
      HEAPF32[(onda >> 2) + p] = Math.min(1, pico);
    }
    return 1;
  },

  StreetWebLiberarAudio__deps: ["$StreetEstudioWeb"],
  StreetWebLiberarAudio: function (id) {
    var carga = StreetEstudioWeb.audios[id];
    if (!carga) return;
    clearTimeout(carga.vencimiento);
    delete StreetEstudioWeb.audios[id];
  }
});
