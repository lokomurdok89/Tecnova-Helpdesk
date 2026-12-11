import { SessionRole } from './session-role';

export interface SessionUser {
  readonly id: string;
  readonly displayName: string;
  readonly role: SessionRole;
}
