export const ticketMessages = {
  created: 'El ticket se creó correctamente.',
  updated: 'Los cambios del ticket se guardaron.',
  statusUpdated: 'El estado del ticket se actualizó.',
  commentAdded: 'El comentario se publicó correctamente.',
  supportAssigned: 'Se concedió acceso al equipo de soporte.',
  supportWithdrawn: 'Se retiró el acceso del equipo de soporte.',
  supportUnavailable: 'No hay una cuenta de soporte habilitada en este momento.',
  notFoundHint: 'Vuelve a la bandeja para buscar otro ticket.',
} as const;

export const ticketWriteNavigation = {
  created: 'ticket-created',
  updated: 'ticket-updated',
} as const;
