import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TicketSummary } from '../models/ticket-summary';
import { priorityLabels, statusLabels } from '../ticket-labels';

@Component({
  selector: 'app-ticket-table',
  imports: [DatePipe, RouterLink],
  templateUrl: './ticket-table.html',
})
export class TicketTable {
  readonly tickets = input.required<readonly TicketSummary[]>();
  readonly caption = input.required<string>();
  protected readonly priorityLabels = priorityLabels;
  protected readonly statusLabels = statusLabels;
}
