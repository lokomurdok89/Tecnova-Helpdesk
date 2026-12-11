export const apiMessages: Readonly<Record<number, string>> = {
  0: 'No se pudo conectar con la mesa de ayuda. Revisa tu conexión e inténtalo otra vez.',
  400: 'Revisa los datos de la solicitud.',
  401: 'Autenticación requerida',
  403: 'No tienes permiso para realizar esta acción.',
  404: 'Ticket no encontrado',
  409: 'El cambio de estado solicitado ya no es válido. Actualiza el ticket e inténtalo otra vez.',
  500: 'No se pudo completar la solicitud. Inténtalo más tarde.',
};

export const invalidCredentialsMessage = 'Correo o contraseña incorrectos';
export const ambiguousSupportTitle = 'No existe un destinatario único de soporte';
