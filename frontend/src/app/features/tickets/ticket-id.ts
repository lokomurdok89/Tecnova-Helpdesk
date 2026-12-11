export function parseTicketId(value: string | null): number | null {
  const maximumInt32 = 2_147_483_647;
  if (!value || !/^\d+$/.test(value)) {
    return null;
  }

  const id = Number(value);
  return Number.isInteger(id) && id > 0 && id <= maximumInt32 ? id : null;
}
