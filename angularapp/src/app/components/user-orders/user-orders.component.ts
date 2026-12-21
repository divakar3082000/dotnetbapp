import { Component, OnInit } from '@angular/core';
import { OrderService } from '../../services/order.service';
import { AuthService } from '../../services/auth.service'; // assuming JWT stores user ID
import { Order } from '../../models/order.model';

@Component({
  selector: 'app-user-orders',
  templateUrl: './user-orders.component.html',
  styleUrls: ['./user-orders.component.css']
})
export class UserOrdersComponent implements OnInit {
  
  orders: Order[] = [];
  userId: number = 0;
  showCancelModal: boolean = false;  // Toggle for showing modal
  orderToCancelId: number | null = null; // Store order ID to cancel

  constructor(private orderService: OrderService, private authService: AuthService) {}

  ngOnInit(): void {
    const storedUserId = this.authService.getUserId(); // returns string
    this.userId = Number(storedUserId); // fetch user ID from token/local storage
    this.orderService.getOrdersByUser(this.userId).subscribe({
      next: (data) => this.orders = data,
      error: (err) => console.error('Error fetching orders:', err)
    });
  }

  cancelOrder(orderId: number): void {
    this.orderToCancelId = orderId;
    this.showCancelModal = true; // Show the confirmation modal
  }

  cancelOrderCancel(): void {
    this.showCancelModal = false; // Close the modal without doing anything
    this.orderToCancelId = null;
  }

  cancelOrderConfirm(): void {
    if (this.orderToCancelId !== null) {
      this.orderService.deleteOrder(this.orderToCancelId).subscribe({
        next: () => {
          this.orders = this.orders.filter(o => o.id !== this.orderToCancelId);
          this.showCancelModal = false;
          this.orderToCancelId = null;
        },
        error: (err) => {
          console.error('Error cancelling order:', err);
          alert('Failed to cancel the order. Please try again.');
        }
      });
    }
  }
}
