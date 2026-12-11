---
name: tecnova-engineering
description: Criterios de ingeniería y validación específicos de Tecnova Helpdesk.
---

# Ingeniería de Tecnova

1. Contrasta cada cambio con el [examen](../../../docs/Examen_Tecnico_Fullstack_NET_Frontend.md); separa requisitos del Helpdesk, mejoras voluntarias y caso logístico.
2. Sigue el caso de uso desde el DTO hasta SQLite. API adapta HTTP, Application coordina, Domain protege invariantes e Infrastructure persiste. El cliente no determina identidad, autor ni fechas.
3. Contrasta Angular y OpenAPI: nombres, enums, filtros, paginación, errores y capacidades por recurso. Cambiar el estado requiere su operación específica.
4. Verifica crear, buscar, comentar, cambiar estado y retirar soporte con identidades independientes. Distingue pruebas unitarias, integración HTTP, pruebas Angular y SQL real.
5. Ante cambios, valida el alcance afectado y reporta lo no probado. No uses datos privados ni publiques claves de firma.
