# Wishlist Feature

## Description

The Wishlist feature allows members to manage their own wishlist items.

Members can:
- Add games to their wishlist.
- View their own wishlist.
- Update wishlist items.
- Delete wishlist items.
- View all wishlist items.
- Filter wishlist items by game or member.

New offers are not allowed for wishlist items
where IsFulfilled is true.

## Architecture

Controller -> Service -> Repository -> Database

DTOs are used for JSON communication between
the frontend and backend.

## Files

- WishlistController.cs: Handles HTTP requests.
- IWishlistService.cs: Defines the service contract.
- WishlistService.cs: Contains business logic. The EF Core queries are in Repositories/WishlistItemRepository.cs.
- WishlistDtos.cs: Contains request and response DTOs.

## Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | /api/wishlist | Get all wishlist items |
| GET | /api/wishlist/mine | Get own wishlist |
| GET | /api/wishlist/{id} | Get item by ID |
| POST | /api/wishlist | Create wishlist item |
| PUT | /api/wishlist/{id} | Update own item |
| DELETE | /api/wishlist/{id} | Delete own item |

## Filters

Filter by game:

GET /api/wishlist?gameId=1

Filter by member:

GET /api/wishlist?memberId=123

Combine filters:

GET /api/wishlist?gameId=1&memberId=123

## Create Request

POST /api/wishlist

```json
{
  "gameId": 12,
  "priority": 5,
  "note": "Looking for this game!"
}
```

## Update Request

PUT /api/wishlist/1

```json
{
  "gameId": 12,
  "priority": 3,
  "note": "Still looking for this game."
}
```

## Business Rules

- Members can only update their own wishlist items.
- Members can only delete their own wishlist items.
- OwnerId is obtained from the authenticated user.
- Priority must be between 1 and 5.
- IsFulfilled cannot be changed through normal CRUD requests.
- New offers are blocked when IsFulfilled is true.