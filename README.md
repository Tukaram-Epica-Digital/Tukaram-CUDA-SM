# Tukaram CUDA SM

**¿Cuántos multiprocesadores de tu NVIDIA están ejecutando cálculos correctos?** Esta aplicación portátil de Windows compara el recuento de SM que declara CUDA con los identificadores observados durante la ejecución de un cálculo INT32 y FP32. La CPU comprueba los resultados de cada hilo.

## Descargas para Windows x64

| Versión | Uso | Paquete |
| --- | --- | --- |
| **2.0** | Una o varias GPU NVIDIA con CUDA. Permite elegir la tarjeta por bus PCI. | [Tukaram-CUDA-SM-2.0.zip](downloads/Tukaram-CUDA-SM-2.0.zip?raw=true) |
| 1.0.1 | Edición específica para ASUS ROG Strix SCAR 16 G634JY y RTX 4090 Laptop. | [Tukaram-CUDA-SM-G634JY-1.0.1.zip](downloads/Tukaram-CUDA-SM-G634JY-1.0.1.zip?raw=true) |

Para uso general, elige la versión 2.0. Cada ZIP incluye el ejecutable, la guía y el código fuente correspondiente. Los ejecutables no tienen firma digital. Puedes [verificar el SHA-256](downloads/SHA256SUMS.txt) o compilar desde las fuentes.

## Primera prueba

1. Extrae el ZIP en una carpeta nueva del PC o de un pendrive. No hace falta formatear el USB.
2. Cierra las aplicaciones con carga gráfica intensa. En un portátil, conecta el cargador.
3. Abre `Tukaram-CUDA-SM.exe` y elige una GPU y **12 rondas**. Si tienes varias tarjetas, también puedes probarlas en serie.
4. Pulsa **Iniciar prueba**. Al terminar, consulta el informe de cada GPU en `Resultados`. La versión 2 guarda un resumen TXT y un CSV con el detalle por SM.

La prueba normal compara **3.145.728 pares de resultados** por GPU. El modo de 120 rondas compara 31.457.280. Puedes detener la ejecución entre rondas.

## Interpretación

| Campo | Qué indica |
| --- | --- |
| SM declarados | Multiprocesadores que CUDA expone al proceso. |
| SM verificados | ID distintos con un mínimo de 128 muestras correctas acumuladas en tres rondas o más, sin diferencias atribuidas al ID. |
| Hilos con errores | Hilos para los que al menos uno de los dos resultados difiere del cálculo de referencia. |
| Cobertura parcial | Faltaron muestras, hubo un cambio de contexto o el recuento resultó incoherente. Conviene repetir la prueba con menos carga concurrente. |

Cada hilo registra el ID lógico de su SM al principio y al final. Cuando cambia, la aplicación comprueba el cálculo y excluye la muestra del desglose por SM. Los ID pueden tener huecos. Una página de 80 casillas es una decisión de presentación. El recuento de la versión 2 se adapta al dispositivo.

Este diagnóstico solo alcanza las unidades visibles para CUDA. No modifica el firmware, no activa SM deshabilitados y no identifica defectos físicos. Tampoco mide FPS, Tensor Cores o estabilidad prolongada.

## Compatibilidad y validación

- Windows 10 u 11 x64, .NET Framework 4.8 y controlador NVIDIA con CUDA. Funciona sin instalar el CUDA Toolkit y sin permisos de administrador.
- La versión 2 selecciona un perfil PTX según la capacidad de cómputo, desde CC 5.0. La ejecución depende del controlador y de su compilador PTX. No se garantiza compatibilidad con todas las tarjetas.
- La primera versión local se probó en una RTX 4090 Laptop con 76 SM observados, 12 rondas y cero diferencias. En la edición pública 1.0.1 se retiró la restricción por nombre del equipo. Se conservan las comprobaciones del modelo y de la GPU.
- La versión 2 se ha comprobado con datos simulados, incluidos recuentos de hasta 256 SM, errores intencionados y tres adaptadores en serie. Falta validación física en otras GPU.

## Código y pruebas

El [código principal](src) y la [edición G634JY](legacy/G634JY) se mantienen por separado. Desde la raíz del proyecto, abre PowerShell y compila con el compilador de .NET Framework.

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path .\build | Out-Null
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32manifest:src\Prueba.manifest /out:build\Tukaram-CUDA-SM.exe src\Prueba.cs src\Panel.cs
```

Para ejecutar las pruebas de recuento y cálculo con datos sintéticos, sin iniciar CUDA, usa la misma sesión de PowerShell.

```powershell
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ /out:build\Comprobar.exe src\Prueba.cs tests\Comprobar.cs
if ($LASTEXITCODE -eq 0) { & .\build\Comprobar.exe }
```

[Guía de la versión 2](docs/USO-2.0.txt) · [Guía del G634JY](legacy/G634JY/LEEME.txt) · [Registro de SM de NVIDIA](https://docs.nvidia.com/cuda/parallel-thread-execution/#special-registers-smid) · [Capacidad de cómputo](https://developer.nvidia.com/cuda/gpus)

Tukaram Épica Digital

