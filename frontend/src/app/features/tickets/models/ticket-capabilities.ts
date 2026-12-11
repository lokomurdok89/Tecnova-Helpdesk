export interface TicketCapabilities {
  readonly assigned: boolean;
  readonly canEdit: boolean;
  readonly canChangeStatus: boolean;
  readonly canManageSupport: boolean;
  readonly canComment: boolean;
}
