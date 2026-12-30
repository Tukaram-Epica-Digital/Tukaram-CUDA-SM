# Tukaram CUDA SM

**¿Cuántos multiprocesadores de tu NVIDIA están ejecutando cálculos correctos?** Esta aplicación portátil de Windows compara el recuento de SM que declara CUDA con los identificadores observados durante la ejecución de un cálculo INT32 y FP32. La CPU comprueba los resultados de cada hilo.

**Novedad de la versión 3.0** · Mide por separado el rendimiento de operaciones de matriz en FP16, BF16, TF32 y FP8 E4M3. Puedes comparar dos ejecuciones en la misma GPU. La edición es preliminar y está pendiente de validación en hardware real.

## Descargas para Windows x64

| Versión | Uso | Paquete |
| --- | --- | --- |
| **3.0 preliminar** | Verificación de SM y benchmark de Tensor Cores con comparación de resultados. | [Tukaram-CUDA-SM-3.0.zip](downloads/Tukaram-CUDA-SM-3.0.zip?raw=true) |
| **2.0** | Una o varias GPU NVIDIA con CUDA. Permite elegir la tarjeta por bus PCI. | [Tukaram-CUDA-SM-2.0.zip](downloads/Tukaram-CUDA-SM-2.0.zip?raw=true) |
| 1.0.1 | Edición específica para ASUS ROG Strix SCAR 16 G634JY y RTX 4090 Laptop. | [Tukaram-CUDA-SM-G634JY-1.0.1.zip](downloads/Tukaram-CUDA-SM-G634JY-1.0.1.zip?raw=true) |

Cada ZIP incluye el ejecutable, la guía y el código fuente correspondiente. Los ejecutables no tienen firma digital. Puedes [verificar el SHA-256](downloads/SHA256SUMS.txt) o compilar desde las fuentes.

## Primera prueba

1. Extrae el ZIP en una carpeta nueva del PC o de un pendrive. No hace falta formatear el USB.
2. Cierra las aplicaciones con carga gráfica intensa. En un portátil, conecta el cargador.
3. Abre `Tukaram-CUDA-SM.exe` y elige una GPU y **12 rondas**. Si tienes varias tarjetas, también puedes probarlas en serie.
4. Pulsa **Iniciar prueba**. Al terminar, consulta el informe de cada GPU en `Resultados`. Las versiones 2 y 3 guardan un resumen TXT y un CSV con el detalle por SM.

La prueba normal compara **3.145.728 pares de resultados** por GPU. El modo de 120 rondas compara 31.457.280. Puedes detener la ejecución entre rondas.

## Interpretación

| Campo | Qué indica |
| --- | --- |
| SM declarados | Multiprocesadores que CUDA expone al proceso. |
| SM verificados | ID distintos con un mínimo de 128 muestras correctas acumuladas en tres rondas o más, sin diferencias atribuidas al ID. |
| Hilos con errores | Hilos para los que al menos uno de los dos resultados difiere del cálculo de referencia. |
| Cobertura parcial | Faltaron muestras, hubo un cambio de contexto o el recuento resultó incoherente. Conviene repetir la prueba con menos carga concurrente. |

Cada hilo registra el ID lógico de su SM al principio y al final. Cuando cambia, la aplicación comprueba el cálculo y excluye la muestra del desglose por SM. Los ID pueden tener huecos. Una página de 80 casillas es una decisión de presentación. El recuento de las versiones 2 y 3 se adapta al dispositivo.

Este diagnóstico solo alcanza las unidades visibles para CUDA. No modifica el firmware, no activa SM deshabilitados y no identifica defectos físicos. La prueba de SM y la de rendimiento responden a preguntas distintas. Una subida de TFLOPS por sí sola no acredita que haya más SM activos.

## Comparar Tensor Cores en la versión 3.0

1. Selecciona la tarjeta en la ventana principal y abre **Tensor Cores**. Pulsa **Iniciar prueba**. Conserva el CSV que empieza por `Tensor-GPU` en la carpeta `Resultados`.
2. En la segunda sesión, vuelve a elegir esa GPU, abre **Tensor Cores**, pulsa **Cargar referencia** y selecciona el CSV anterior. Pulsa **Iniciar prueba** para guardar la comparación.
3. Repite ambas mediciones con el mismo perfil de potencia, refrigeración y carga de fondo. Comprueba en el TXT los nueve tiempos, el rango y las diferencias de cálculo. La aplicación marca dispersión alta cuando el rango supera el 10 % de la mediana.

| Entrada | Perfil de esta versión | Capacidad de cómputo mínima |
| --- | --- | --- |
| FP16 | m16n8k8 en Turing, m16n8k16 desde Ampere | 7.5 |
| BF16 | m16n8k16 | 8.0 |
| TF32 | m16n8k8 | 8.0 |
| FP8 E4M3 | m16n8k32 con PTX 8.4 | 8.9 |

El microbenchmark ejecuta MMA densa con acumuladores FP32, cuatro cadenas independientes y dos FLOP por operación de multiplicar y sumar. Cronometra cada lanzamiento con eventos CUDA y calcula la mediana de nueve mediciones tras calentar. La CPU contrasta todos los valores finales del patrón de prueba. Si hay errores o falta un perfil, el formato queda sin puntuación. El resultado depende del dispositivo y del compilador PTX del controlador.

El protocolo comprueba el modelo, bus PCI y capacidad CUDA al importar una referencia. Admite cambios de SM declarados y versión de API CUDA. Elige siempre la misma tarjeta física. El cambio porcentual es `100 × (actual / referencia − 1)`. El rendimiento de este kernel no equivale a los FPS de un juego o a la velocidad de inferencia de un modelo.

[Guía del benchmark y protocolo](docs/USO-3.0.txt) · [Instrucción MMA de NVIDIA](https://docs.nvidia.com/cuda/parallel-thread-execution/#warp-level-matrix-instructions-mma) · [Eventos CUDA](https://docs.nvidia.com/cuda/cuda-driver-api/group__CUDA__EVENT.html)

## Compatibilidad y validación

- Windows 10 u 11 x64, .NET Framework 4.8 y controlador NVIDIA con CUDA. Funciona sin instalar el CUDA Toolkit y sin permisos de administrador.
- Cada versión desde la 2 selecciona un perfil PTX según la capacidad de cómputo, desde CC 5.0. La ejecución depende del controlador y de su compilador PTX. No se garantiza compatibilidad con todas las tarjetas.
- La primera versión local se probó en una RTX 4090 Laptop con 76 SM observados, 12 rondas y cero diferencias. En la edición pública 1.0.1 se retiró la restricción por nombre del equipo. Se conservan las comprobaciones del modelo y de la GPU.
- La versión 2 se ha comprobado con datos simulados, incluidos recuentos de hasta 256 SM, errores intencionados y tres adaptadores en serie. Falta validación física en otras GPU.
- La versión 3 ha superado pruebas de CPU con entradas sintéticas, errores inducidos e importación de CSV. Faltan la compilación JIT en el controlador y la medición sobre GPU física. Los datos de la primera versión no validan los kernels nuevos.

## Código y pruebas

El [código principal](src) corresponde a la 3.0. Siguen disponibles el [código de la 2.0](https://github.com/Tukaram-Epica-Digital/Tukaram-CUDA-SM/tree/bf327dc4fe61408af2798f09b2dcedd5ddc4a6f0/src) y la [edición G634JY](legacy/G634JY). Desde la raíz del proyecto, abre PowerShell y compila con el compilador de .NET Framework.

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path .\build | Out-Null
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32manifest:src\Prueba.manifest /out:build\Tukaram-CUDA-SM.exe src\Prueba.cs src\Panel.cs src\Tensor.cs src\TensorPanel.cs
```

Para ejecutar las pruebas de recuento y cálculo con datos sintéticos, sin iniciar CUDA, usa la misma sesión de PowerShell.

```powershell
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ /out:build\Comprobar.exe src\Prueba.cs tests\Comprobar.cs
if ($LASTEXITCODE -eq 0) { & .\build\Comprobar.exe }
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ /out:build\TensorTests.exe src\Prueba.cs src\Tensor.cs tests\TensorTests.cs
if ($LASTEXITCODE -eq 0) { & .\build\TensorTests.exe }
```

[Guía de la versión 2](docs/USO-2.0.txt) · [Guía del G634JY](legacy/G634JY/LEEME.txt) · [Registro de SM de NVIDIA](https://docs.nvidia.com/cuda/parallel-thread-execution/#special-registers-smid) · [Capacidad de cómputo](https://developer.nvidia.com/cuda/gpus)

Tukaram Épica Digital

