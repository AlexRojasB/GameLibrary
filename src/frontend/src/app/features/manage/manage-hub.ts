import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

import { CountUp } from '../../shared/count-up/count-up';
import { ShelfCountsService } from '../library/shelf-counts.service';

@Component({
  selector: 'app-manage-hub',
  imports: [RouterLink, CountUp],
  templateUrl: './manage-hub.html',
  styleUrl: './manage-hub.scss',
})
export class ManageHub {
  private readonly shelfCounts = inject(ShelfCountsService);
  protected readonly counts = this.shelfCounts.counts;

  constructor() {
    this.shelfCounts.load();
  }
}
