import { describe, expect, it } from 'vitest';
import { availableTicketStatuses } from './available-ticket-statuses';

describe('availableTicketStatuses', () => {
  it('allows a direct advance to any later state', () => {
    expect(availableTicketStatuses('Open')).toEqual(['InProgress', 'Resolved', 'Closed']);
    expect(availableTicketStatuses('InProgress')).toEqual(['Resolved', 'Closed']);
  });

  it('supports reopening a resolved ticket but never a closed ticket', () => {
    expect(availableTicketStatuses('Resolved')).toEqual(['InProgress', 'Closed']);
    expect(availableTicketStatuses('Closed')).toEqual([]);
  });
});
